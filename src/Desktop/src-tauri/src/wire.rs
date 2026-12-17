use serde::{Deserialize, Serialize};
use std::future::Future;
use std::sync::atomic::{AtomicU64, Ordering};

pub const VERSION: u32 = 1;
pub const MAX_PAYLOAD: usize = 1_048_576;
const GET_STATUS: u8 = 0;
const SET_STUDY_MODE: u8 = 1;
const GET_AGENT_INFO: u8 = 4;
pub const STUDY_MODE_CAPABILITY: &str = "studyMode";
static REQUEST_ID: AtomicU64 = AtomicU64::new(0);

#[derive(Clone, Copy, Debug, Eq, PartialEq, Serialize)]
#[serde(rename_all = "camelCase")]
pub enum Fault {
    Unavailable,
    Unauthorized,
    Incompatible,
    Unsupported,
    InvalidResponse,
    OperationFailed,
}

#[derive(Clone, Copy, Debug, Deserialize, Eq, PartialEq, Serialize)]
#[serde(rename_all = "camelCase")]
enum EnforcementState {
    Active,
    Inactive,
    Unavailable,
    HelperUnavailable,
}

#[derive(Debug, Deserialize, Eq, PartialEq, Serialize)]
#[serde(rename_all = "camelCase")]
struct SessionStatus {
    is_enabled: bool,
    #[serde(skip_serializing_if = "Option::is_none")]
    session_enforced: Option<bool>,
    #[serde(skip_serializing_if = "Option::is_none")]
    applications: Option<EnforcementState>,
    #[serde(skip_serializing_if = "Option::is_none")]
    folders: Option<EnforcementState>,
    #[serde(skip_serializing_if = "Option::is_none")]
    sites: Option<EnforcementState>,
}

impl SessionStatus {
    fn validate(self) -> Result<Self, Fault> {
        let categories = [self.applications, self.folders, self.sites];
        if categories
            .iter()
            .all(|item| item.is_some() == self.session_enforced.is_some())
        {
            Ok(self)
        } else {
            Err(Fault::InvalidResponse)
        }
    }
}

#[derive(Debug, Deserialize, Eq, PartialEq, Serialize)]
#[serde(rename_all = "camelCase")]
struct AgentInfo {
    agent_version: String,
    min_protocol_version: u32,
    max_protocol_version: u32,
    platform: String,
    capabilities: Vec<String>,
}

impl AgentInfo {
    fn validate(self) -> Result<Self, Fault> {
        let mut unique = std::collections::BTreeSet::new();
        if self.agent_version.is_empty()
            || self.platform.is_empty()
            || self.min_protocol_version == 0
            || self.min_protocol_version > self.max_protocol_version
            || self
                .capabilities
                .iter()
                .any(|value| value.is_empty() || !unique.insert(value))
        {
            return Err(Fault::InvalidResponse);
        }
        if !(self.min_protocol_version..=self.max_protocol_version).contains(&VERSION) {
            return Err(Fault::Incompatible);
        }
        if !self
            .capabilities
            .iter()
            .any(|name| name == STUDY_MODE_CAPABILITY)
        {
            return Err(Fault::Unsupported);
        }
        Ok(self)
    }
}

#[derive(Debug, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct Snapshot {
    agent_info: AgentInfo,
    session: SessionStatus,
}

#[derive(Debug, Serialize)]
#[serde(rename_all = "camelCase")]
struct Request<'a> {
    command: u8,
    protocol_version: u32,
    request_id: &'a str,
    #[serde(skip_serializing_if = "Option::is_none")]
    set_study_mode: Option<SetStudyMode>,
}

#[derive(Debug, Serialize)]
struct SetStudyMode {
    enabled: bool,
}

#[derive(Debug, Deserialize)]
#[serde(rename_all = "camelCase")]
struct Reply {
    success: bool,
    agent_info: Option<AgentInfo>,
    study_mode_status: Option<SessionStatus>,
    error_code: Option<String>,
}

pub trait Transport: Send + Sync {
    fn exchange(&self, request: Vec<u8>) -> impl Future<Output = Result<Vec<u8>, Fault>> + Send;
}

pub struct DesktopAgent<T>(pub T);

impl<T: Transport> DesktopAgent<T> {
    async fn request(&self, command: u8, enabled: Option<bool>) -> Result<Reply, Fault> {
        let id = REQUEST_ID.fetch_add(1, Ordering::Relaxed).to_string();
        let data = serde_json::to_vec(&Request {
            command,
            protocol_version: VERSION,
            request_id: &id,
            set_study_mode: enabled.map(|enabled| SetStudyMode { enabled }),
        })
        .map_err(|_| Fault::OperationFailed)?;
        let reply = self.0.exchange(data).await?;
        decode_reply(&reply, &id, command)
    }

    async fn info(&self) -> Result<AgentInfo, Fault> {
        self.request(GET_AGENT_INFO, None)
            .await?
            .agent_info
            .ok_or(Fault::InvalidResponse)?
            .validate()
    }

    async fn status(&self, agent_info: AgentInfo) -> Result<Snapshot, Fault> {
        let session = self
            .request(GET_STATUS, None)
            .await?
            .study_mode_status
            .ok_or(Fault::InvalidResponse)?
            .validate()?;
        Ok(Snapshot {
            agent_info,
            session,
        })
    }

    pub async fn snapshot(&self) -> Result<Snapshot, Fault> {
        self.status(self.info().await?).await
    }

    pub async fn set_study_mode(&self, enabled: bool) -> Result<Snapshot, Fault> {
        let info = self.info().await?;
        self.request(SET_STUDY_MODE, Some(enabled)).await?;
        self.status(info).await
    }
}

fn decode_reply(data: &[u8], id: &str, command: u8) -> Result<Reply, Fault> {
    let raw: serde_json::Value =
        serde_json::from_slice(data).map_err(|_| Fault::InvalidResponse)?;
    let fields = raw.as_object().ok_or(Fault::InvalidResponse)?;
    if fields.contains_key("command") {
        return Err(Fault::InvalidResponse);
    }
    if let Some(version) = fields.get("protocolVersion") {
        match version.as_u64() {
            Some(value) if value != u64::from(VERSION) => return Err(Fault::Incompatible),
            None => return Err(Fault::InvalidResponse),
            _ => {}
        }
    }
    if let Some(kind) = fields.get("kind")
        && kind.as_str() != Some("response")
    {
        return Err(Fault::InvalidResponse);
    }
    if let Some(request_id) = fields.get("requestId")
        && request_id.as_str() != Some(id)
    {
        return Err(Fault::InvalidResponse);
    }
    for field in ["agentInfo", "errorCode"] {
        if fields.get(field).is_some_and(serde_json::Value::is_null) {
            return Err(Fault::InvalidResponse);
        }
    }
    if let Some(status) = fields.get("studyModeStatus") {
        for field in ["sessionEnforced", "applications", "folders", "sites"] {
            if status.get(field).is_some_and(serde_json::Value::is_null) {
                return Err(Fault::InvalidResponse);
            }
        }
    }
    let reply: Reply = serde_json::from_value(raw).map_err(|_| Fault::InvalidResponse)?;
    if (reply.success && reply.error_code.is_some())
        || (!reply.success && reply.agent_info.is_some())
    {
        return Err(Fault::InvalidResponse);
    }
    if reply.success {
        Ok(reply)
    } else {
        Err(match reply.error_code.as_deref() {
            Some("Unauthorized") => Fault::Unauthorized,
            Some("UnsupportedProtocolVersion") => Fault::Incompatible,
            Some("Unavailable") => Fault::Unavailable,
            Some("UnknownCommand") if command == GET_AGENT_INFO => Fault::Unsupported,
            _ => Fault::OperationFailed,
        })
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use serde_json::json;

    #[test]
    fn current_command_and_payload_shape_follow_generated_wire_schema() {
        let schema: serde_json::Value = serde_json::from_str(include_str!(
            "../../../../contracts/ui-agent-ipc.schema.json"
        ))
        .unwrap();
        let commands = &schema["$defs"]["AgentCommandType"];
        assert_eq!(commands["enum"][0], GET_STATUS);
        assert_eq!(commands["enum"][1], SET_STUDY_MODE);
        assert_eq!(commands["enum"][4], GET_AGENT_INFO);
        assert_eq!(commands["x-enumNames"][4], "GetAgentInfo");
        let request = Request {
            command: SET_STUDY_MODE,
            protocol_version: VERSION,
            request_id: "example",
            set_study_mode: Some(SetStudyMode { enabled: false }),
        };
        assert_eq!(
            serde_json::to_value(request).unwrap(),
            json!({"command":1,"protocolVersion":1,"requestId":"example","setStudyMode":{"enabled":false}})
        );
    }

    #[test]
    fn classifies_wire_failures_without_user_text_or_downgrading() {
        for (frame, expected) in [
            (
                r#"{"success":false,"errorCode":"Unauthorized"}"#,
                Fault::Unauthorized,
            ),
            (
                r#"{"success":false,"errorCode":"UnsupportedProtocolVersion"}"#,
                Fault::Incompatible,
            ),
            (
                r#"{"success":false,"errorCode":"UnknownCommand"}"#,
                Fault::Unsupported,
            ),
            (
                r#"{"success":false,"errorCode":"Unavailable"}"#,
                Fault::Unavailable,
            ),
            (
                r#"{"success":false,"error":"Private test path"}"#,
                Fault::OperationFailed,
            ),
            (
                r#"{"success":true,"protocolVersion":2}"#,
                Fault::Incompatible,
            ),
            (
                r#"{"success":true,"protocolVersion":null}"#,
                Fault::InvalidResponse,
            ),
            (
                r#"{"success":true,"requestId":"someone-else"}"#,
                Fault::InvalidResponse,
            ),
            (r#"{"success":true,"kind":"event"}"#, Fault::InvalidResponse),
            (r#"{"success":true,"command":0}"#, Fault::InvalidResponse),
            (
                r#"{"success":true,"kind":"response","errorCode":"Unauthorized"}"#,
                Fault::InvalidResponse,
            ),
            (
                r#"{"success":true,"studyModeStatus":{"isEnabled":false,"sessionEnforced":null}}"#,
                Fault::InvalidResponse,
            ),
        ] {
            assert_eq!(
                decode_reply(frame.as_bytes(), "mine", GET_AGENT_INFO).unwrap_err(),
                expected
            );
        }
    }

    #[test]
    fn mutating_command_cannot_run_without_the_advertised_capability() {
        struct DiscoveryOnly(std::sync::Mutex<Vec<u64>>, &'static [&'static str]);
        impl Transport for DiscoveryOnly {
            async fn exchange(&self, data: Vec<u8>) -> Result<Vec<u8>, Fault> {
                let request: serde_json::Value = serde_json::from_slice(&data).unwrap();
                self.0
                    .lock()
                    .unwrap()
                    .push(request["command"].as_u64().unwrap());
                Ok(serde_json::to_vec(&json!({
                    "success": true, "requestId": request["requestId"], "agentInfo":{
                        "agentVersion":"0.1.0", "minProtocolVersion":1, "maxProtocolVersion":1,
                        "platform":"windows", "capabilities":self.1
                    }
                }))
                .unwrap())
            }
        }
        let runtime = tokio::runtime::Builder::new_current_thread()
            .build()
            .unwrap();
        runtime.block_on(async {
            for caps in [&[] as &[&str], &["futureOnly"]] {
                let agent = DesktopAgent(DiscoveryOnly(std::sync::Mutex::new(Vec::new()), caps));
                assert_eq!(
                    agent.set_study_mode(true).await.unwrap_err(),
                    Fault::Unsupported
                );
                assert_eq!(*agent.0.0.lock().unwrap(), vec![u64::from(GET_AGENT_INFO)]);
            }
        });
    }

    #[test]
    fn legacy_status_absence_stays_unknown_and_partial_status_is_malformed() {
        let raw = br#"{"success":true,"studyModeStatus":{"isEnabled":true},"newField":[]}"#;
        let status = decode_reply(raw, "v1", GET_STATUS)
            .unwrap()
            .study_mode_status
            .unwrap();
        assert_eq!(status.session_enforced, None);
        assert!(status.validate().is_ok());

        let raw =
            br#"{"success":true,"studyModeStatus":{"isEnabled":false,"applications":"active"}}"#;
        let status = decode_reply(raw, "v1", GET_STATUS)
            .unwrap()
            .study_mode_status
            .unwrap();
        assert_eq!(status.validate().unwrap_err(), Fault::InvalidResponse);
    }
}
