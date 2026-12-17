use crate::wire::{Fault, MAX_PAYLOAD, Transport};
use std::io;
#[cfg(all(feature = "custom-protocol", not(feature = "synthetic-fixture")))]
use std::os::windows::io::AsRawHandle;
use std::os::windows::io::{FromRawHandle, IntoRawHandle, OwnedHandle};
use std::ptr::{null, null_mut};
use std::time::Duration;
use tokio::io::{AsyncBufReadExt, AsyncRead, AsyncReadExt, AsyncWrite, AsyncWriteExt, BufReader};
use tokio::net::windows::named_pipe::NamedPipeClient;
use tokio::time::{sleep, timeout};
use windows_sys::Win32::Foundation::{ERROR_PIPE_BUSY, INVALID_HANDLE_VALUE};
#[cfg(all(feature = "custom-protocol", not(feature = "synthetic-fixture")))]
use windows_sys::Win32::Foundation::{ERROR_SUCCESS, HANDLE, LocalFree};
#[cfg(all(feature = "custom-protocol", not(feature = "synthetic-fixture")))]
use windows_sys::Win32::Security::Authorization::{GetSecurityInfo, SE_FILE_OBJECT};
#[cfg(all(feature = "custom-protocol", not(feature = "synthetic-fixture")))]
use windows_sys::Win32::Security::{
    IsWellKnownSid, OWNER_SECURITY_INFORMATION, PSECURITY_DESCRIPTOR, PSID, WinLocalSystemSid,
};
use windows_sys::Win32::Storage::FileSystem::{
    CreateFileW, FILE_FLAG_OVERLAPPED, FILE_READ_DATA, FILE_WRITE_DATA, OPEN_EXISTING,
    READ_CONTROL, SECURITY_IDENTIFICATION, SECURITY_SQOS_PRESENT, SYNCHRONIZE,
};

#[cfg(all(feature = "custom-protocol", not(feature = "synthetic-fixture")))]
const PIPE: &str = r"\\.\pipe\FocusManager.Agent.Pipe";
#[cfg(feature = "synthetic-fixture")]
pub const FIXTURE_PIPE_PREFIX: &str = r"\\.\pipe\FocusManager.Synthetic.";
const DEADLINE: Duration = Duration::from_secs(3);

pub enum WindowsPipe {
    #[cfg(all(feature = "custom-protocol", not(feature = "synthetic-fixture")))]
    Production,
    #[cfg(feature = "synthetic-fixture")]
    Synthetic(String),
    #[cfg(all(not(feature = "custom-protocol"), not(feature = "synthetic-fixture")))]
    Disabled,
}

struct VerifiedPipe<T>(T);

impl<T> VerifiedPipe<T> {
    fn verify(handle: T, is_trusted: impl FnOnce(&T) -> bool) -> Result<Self, Fault> {
        if is_trusted(&handle) {
            Ok(Self(handle))
        } else {
            // Dropping the untrusted handle happens without sending any bytes.
            Err(Fault::Unavailable)
        }
    }

    fn try_map<U>(
        self,
        convert: impl FnOnce(T) -> Result<U, Fault>,
    ) -> Result<VerifiedPipe<U>, Fault> {
        convert(self.0).map(VerifiedPipe)
    }
}

impl WindowsPipe {
    fn address(&self) -> Option<&str> {
        match self {
            #[cfg(all(feature = "custom-protocol", not(feature = "synthetic-fixture")))]
            Self::Production => Some(PIPE),
            #[cfg(feature = "synthetic-fixture")]
            Self::Synthetic(address) => address.starts_with(FIXTURE_PIPE_PREFIX).then_some(address),
            #[cfg(all(not(feature = "custom-protocol"), not(feature = "synthetic-fixture")))]
            Self::Disabled => None,
        }
    }

    fn trust(&self, _handle: &OwnedHandle) -> bool {
        match self {
            #[cfg(all(feature = "custom-protocol", not(feature = "synthetic-fixture")))]
            Self::Production => owned_by_local_system(_handle),
            #[cfg(feature = "synthetic-fixture")]
            Self::Synthetic(_) => true,
            #[cfg(all(not(feature = "custom-protocol"), not(feature = "synthetic-fixture")))]
            Self::Disabled => false,
        }
    }

    async fn connect(&self) -> Result<VerifiedPipe<NamedPipeClient>, Fault> {
        let address = self.address().ok_or(Fault::Unavailable)?;
        loop {
            let handle = match open(address) {
                Ok(found) => found,
                Err(error) if error.raw_os_error() == Some(ERROR_PIPE_BUSY as i32) => {
                    sleep(Duration::from_millis(25)).await;
                    continue;
                }
                Err(_) => return Err(Fault::Unavailable),
            };
            return VerifiedPipe::verify(handle, |candidate| self.trust(candidate))?.try_map(
                |trusted_handle| {
                    // SAFETY: this is an owned overlapped pipe handle. Tokio takes ownership.
                    unsafe { NamedPipeClient::from_raw_handle(trusted_handle.into_raw_handle()) }
                        .map_err(|_| Fault::Unavailable)
                },
            );
        }
    }
}

impl Transport for WindowsPipe {
    async fn exchange(&self, mut request: Vec<u8>) -> Result<Vec<u8>, Fault> {
        if request.len() > MAX_PAYLOAD {
            return Err(Fault::OperationFailed);
        }
        request.push(b'\n');
        timeout(DEADLINE, async {
            write_request(self.connect().await?, &request).await
        })
        .await
        .map_err(|_| Fault::Unavailable)?
    }
}

async fn write_request<T: AsyncRead + AsyncWrite + Unpin>(
    mut pipe: VerifiedPipe<T>,
    request: &[u8],
) -> Result<Vec<u8>, Fault> {
    pipe.0
        .write_all(request)
        .await
        .map_err(|_| Fault::Unavailable)?;
    read_frame(&mut pipe.0).await
}

pub async fn read_frame(stream: &mut (impl AsyncRead + Unpin)) -> Result<Vec<u8>, Fault> {
    // At most the payload plus CR/LF may enter the response buffer.
    let mut limited = BufReader::new(stream).take((MAX_PAYLOAD + 2) as u64);
    let mut frame = Vec::new();
    if limited
        .read_until(b'\n', &mut frame)
        .await
        .map_err(|_| Fault::Unavailable)?
        == 0
    {
        return Err(Fault::Unavailable);
    }
    if frame.pop() != Some(b'\n') {
        return Err(Fault::InvalidResponse);
    }
    if frame.last() == Some(&b'\r') {
        frame.pop();
    }
    if frame.len() > MAX_PAYLOAD || frame.starts_with(b"\xef\xbb\xbf") {
        return Err(Fault::InvalidResponse);
    }
    Ok(frame)
}

fn open(address: &str) -> io::Result<OwnedHandle> {
    let path: Vec<u16> = address.encode_utf16().chain([0]).collect();
    // GENERIC_WRITE would also request FILE_CREATE_PIPE_INSTANCE, which clients
    // must not have. Identification QoS prevents server impersonation of this UI.
    // SAFETY: path is a NUL-terminated UTF-16 string and optional pointers are null.
    let handle = unsafe {
        CreateFileW(
            path.as_ptr(),
            FILE_READ_DATA | FILE_WRITE_DATA | READ_CONTROL | SYNCHRONIZE,
            0,
            null(),
            OPEN_EXISTING,
            FILE_FLAG_OVERLAPPED | SECURITY_SQOS_PRESENT | SECURITY_IDENTIFICATION,
            null_mut(),
        )
    };
    if handle == INVALID_HANDLE_VALUE {
        Err(io::Error::last_os_error())
    } else {
        // SAFETY: CreateFileW returned a newly owned, valid Windows handle.
        Ok(unsafe { OwnedHandle::from_raw_handle(handle) })
    }
}

#[cfg(all(feature = "custom-protocol", not(feature = "synthetic-fixture")))]
fn owned_by_local_system(handle: &OwnedHandle) -> bool {
    let mut owner: PSID = null_mut();
    let mut descriptor: PSECURITY_DESCRIPTOR = null_mut();
    // SAFETY: the pipe stays live; Windows initializes the out parameters and owns
    // the SID's backing allocation until that security descriptor is freed.
    unsafe {
        let result = GetSecurityInfo(
            handle.as_raw_handle() as HANDLE,
            SE_FILE_OBJECT,
            OWNER_SECURITY_INFORMATION,
            &mut owner,
            null_mut(),
            null_mut(),
            null_mut(),
            &mut descriptor,
        );
        let trusted = result == ERROR_SUCCESS
            && !owner.is_null()
            && IsWellKnownSid(owner, WinLocalSystemSid) != 0;
        if !descriptor.is_null() {
            LocalFree(descriptor);
        }
        trusted
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    #[cfg(all(not(feature = "custom-protocol"), not(feature = "synthetic-fixture")))]
    fn default_dev_transport_has_no_address_and_refuses_exchange() {
        let endpoint = WindowsPipe::Disabled;
        assert_eq!(endpoint.address(), None);
        let runtime = tokio::runtime::Builder::new_current_thread()
            .enable_time()
            .build()
            .unwrap();
        assert_eq!(
            runtime.block_on(endpoint.exchange(b"{}".to_vec())),
            Err(Fault::Unavailable)
        );
    }

    #[test]
    #[cfg(all(feature = "custom-protocol", not(feature = "synthetic-fixture")))]
    fn bundled_only_build_selects_the_fixed_native_endpoint() {
        assert_eq!(WindowsPipe::Production.address(), Some(PIPE));
    }

    #[test]
    #[cfg(feature = "synthetic-fixture")]
    fn fixture_transport_rejects_addresses_outside_its_synthetic_namespace() {
        for address in [
            r"\\.\pipe\FocusManager.Agent.Pipe",
            r"\\host\pipe\FocusManager.Synthetic.1",
        ] {
            assert_eq!(WindowsPipe::Synthetic(address.into()).address(), None);
        }
        let address = format!("{FIXTURE_PIPE_PREFIX}1.2");
        assert_eq!(
            WindowsPipe::Synthetic(address.clone()).address(),
            Some(address.as_str())
        );
    }

    #[test]
    fn failed_owner_check_drops_handle_without_writing() {
        let runtime = tokio::runtime::Builder::new_current_thread()
            .build()
            .unwrap();
        runtime.block_on(async {
            let (candidate, mut peer) = tokio::io::duplex(16);
            let caller = VerifiedPipe::verify(candidate, |_| false);
            let outcome = match caller {
                Ok(verified) => {
                    write_request(
                        verified,
                        b"private
",
                    )
                    .await
                }
                Err(fault) => Err(fault),
            };
            assert_eq!(outcome, Err(Fault::Unavailable));
            let mut received = Vec::new();
            peer.read_to_end(&mut received).await.unwrap();
            assert!(received.is_empty());
        });
    }

    #[test]
    fn bounded_framing_accepts_lf_crlf_and_rejects_bom_and_overflow() {
        let runtime = tokio::runtime::Builder::new_current_thread()
            .build()
            .unwrap();
        runtime.block_on(async {
            let mut lf: &[u8] = b"{}\n";
            let mut crlf: &[u8] = b"{}\r\n";
            let mut bom: &[u8] = b"\xef\xbb\xbf{}\n";
            let mut partial: &[u8] = b"{}";
            assert_eq!(read_frame(&mut lf).await.unwrap(), b"{}");
            assert_eq!(read_frame(&mut crlf).await.unwrap(), b"{}");
            assert_eq!(read_frame(&mut bom).await, Err(Fault::InvalidResponse));
            assert_eq!(read_frame(&mut partial).await, Err(Fault::InvalidResponse));
            let exact = [vec![b'a'; MAX_PAYLOAD], b"\r\n".to_vec()].concat();
            assert_eq!(
                read_frame(&mut exact.as_slice()).await.unwrap().len(),
                MAX_PAYLOAD
            );
            let huge = [vec![b'a'; MAX_PAYLOAD + 1], b"\n".to_vec()].concat();
            assert_eq!(
                read_frame(&mut huge.as_slice()).await,
                Err(Fault::InvalidResponse)
            );
        });
    }
}
