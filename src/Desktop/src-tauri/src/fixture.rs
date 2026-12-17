//! Debug-only fake on a separate local pipe. No real agent, enforcement, registry or service.
use crate::windows_pipe::{FIXTURE_PIPE_PREFIX, WindowsPipe, read_frame};
use crate::wire::STUDY_MODE_CAPABILITY;
use serde_json::{Value, json};
use std::io;
use std::time::{Duration, SystemTime, UNIX_EPOCH};
use tokio::io::{AsyncReadExt, AsyncWriteExt};
use tokio::net::windows::named_pipe::ServerOptions;
use tokio::time::timeout;

pub async fn start() -> io::Result<WindowsPipe> {
    let start = SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .unwrap_or_default();
    let address = format!(
        "{FIXTURE_PIPE_PREFIX}{}.{}",
        std::process::id(),
        start.as_nanos()
    );
    let scenario = std::env::var("FOCUSMANAGER_SYNTHETIC_SCENARIO").unwrap_or_default();
    if scenario == "unavailable" {
        return Ok(WindowsPipe::Synthetic(address));
    }

    let mut connection = ServerOptions::new()
        .first_pipe_instance(true)
        .reject_remote_clients(true)
        .create(&address)?;
    let server_address = address.clone();
    tauri::async_runtime::spawn(async move {
        let mut enabled = false;
        while connection.connect().await.is_ok() {
            // Reserve a new local listening instance before releasing the connected instance.
            let Ok(next) = ServerOptions::new()
                .reject_remote_clients(true)
                .create(&server_address)
            else {
                break;
            };
            let mut peer = std::mem::replace(&mut connection, next);
            let _ = timeout(Duration::from_secs(2), async {
                let Ok(frame) = read_frame(&mut peer).await else {
                    return;
                };
                let Ok(request) = serde_json::from_slice::<Value>(&frame) else {
                    return;
                };
                let mut reply = respond(&request, &scenario, &mut enabled);
                if let Some(id) = request["requestId"].as_str() {
                    reply["requestId"] = json!(id);
                }
                let mut bytes = serde_json::to_vec(&reply).expect("serializable fixture");
                bytes.push(b'\n');
                if peer.write_all(&bytes).await.is_ok() {
                    // Keep the connection alive until the client has consumed its reply.
                    let _ = peer.read(&mut [0]).await;
                }
            })
            .await;
        }
    });
    Ok(WindowsPipe::Synthetic(address))
}

fn respond(request: &Value, scenario: &str, enabled: &mut bool) -> Value {
    match scenario {
        "unauthorized" => return json!({"success": false, "errorCode": "Unauthorized"}),
        "incompatible" => {
            return json!({"success": false, "errorCode": "UnsupportedProtocolVersion"});
        }
        _ => {}
    }
    if request["protocolVersion"] != 1 {
        return json!({"success": false, "errorCode": "UnsupportedProtocolVersion"});
    }
    match request["command"].as_u64() {
        Some(4) => json!({"success": true, "kind":"response", "protocolVersion":1, "agentInfo":{
            "agentVersion":"0.1.0", "minProtocolVersion":1, "maxProtocolVersion":1, "platform":"windows", "capabilities":[STUDY_MODE_CAPABILITY]
        }}),
        Some(0) if scenario == "legacy-status" => json!({
            "success":true,"studyModeStatus":{"isEnabled":*enabled}
        }),
        Some(0) => json!({"success":true,"studyModeStatus":{
            "isEnabled":*enabled, "sessionEnforced":*enabled,
            "applications":if *enabled {"active"} else {"inactive"},
            "folders":if *enabled {"helperUnavailable"} else {"inactive"},
            "sites":if *enabled {"unavailable"} else {"inactive"}
        }}),
        Some(1) => {
            if let Some(value) = request["setStudyMode"]["enabled"].as_bool() {
                *enabled = value;
                json!({"success":true})
            } else {
                json!({"success":false,"errorCode":"InvalidRequest"})
            }
        }
        _ => json!({"success":false,"errorCode":"UnknownCommand"}),
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn fake_protocol_states_without_opening_a_pipe() {
        let mut enabled = false;
        assert_eq!(
            respond(&json!({"command":4,"protocolVersion":1}), "", &mut enabled)["agentInfo"]["platform"],
            "windows"
        );
        assert_eq!(
            respond(
                &json!({"command":1,"protocolVersion":1,"setStudyMode":{"enabled":true}}),
                "",
                &mut enabled
            )["success"],
            true
        );
        assert_eq!(
            respond(&json!({"command":0,"protocolVersion":1}), "", &mut enabled)["studyModeStatus"]
                ["folders"],
            "helperUnavailable"
        );
        assert_eq!(
            respond(
                &json!({"command":1,"protocolVersion":1,"setStudyMode":{"enabled":false}}),
                "",
                &mut enabled
            )["success"],
            true
        );
        assert_eq!(
            respond(&json!({"command":0,"protocolVersion":1}), "", &mut enabled)["studyModeStatus"]
                ["sessionEnforced"],
            false
        );
        assert_eq!(
            respond(
                &json!({"command":4,"protocolVersion":1}),
                "unauthorized",
                &mut enabled
            )["errorCode"],
            "Unauthorized"
        );
    }
}
