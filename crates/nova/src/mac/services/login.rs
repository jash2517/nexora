//! Start at login: inside a `.app` bundle, registers with macOS's
//! ServiceManagement (`SMAppService.mainAppService`, macOS 13+) so it shows
//! in System Settings > General > Login Items. When running as a bare binary
//! (e.g. `target/debug/Nexora`, where `SMAppService` returns `EINVAL`), falls
//! back to a standard user LaunchAgent plist at
//! `~/Library/LaunchAgents/com.nexora.login.plist`.

use objc2::msg_send;
use objc2::rc::Retained;
use objc2::runtime::{AnyClass, AnyObject};
use objc2_foundation::NSError;
use std::path::{Path, PathBuf};

const LAUNCH_AGENT_LABEL: &str = "com.nexora.login";

#[link(name = "ServiceManagement", kind = "framework")]
extern "C" {
    /// Referenced so the framework (and its SMAppService class) gets linked.
    static SMAppServiceErrorDomain: *const std::ffi::c_void;
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Status {
    Off,
    On,
    /// Registered, but the person has to allow it in System Settings.
    NeedsApproval,
    /// macOS can't find this app's service (SMAppService says "not found").
    NotFound,
    /// No SMAppService on this macOS (before 13).
    Unavailable,
}

fn is_app_bundle() -> bool {
    let Ok(exe) = std::env::current_exe() else { return false };
    let Some(contents) = exe.parent().and_then(Path::parent) else { return false };
    let Some(bundle) = contents.parent() else { return false };
    bundle.extension().is_some_and(|e| e == "app") && contents.join("Info.plist").is_file()
}

fn launch_agent_path() -> Option<PathBuf> {
    let home = std::env::var_os("HOME").map(PathBuf::from)?;
    Some(home.join("Library").join("LaunchAgents").join(format!("{LAUNCH_AGENT_LABEL}.plist")))
}

fn xml_escape(s: &str) -> String {
    let mut out = String::with_capacity(s.len());
    for ch in s.chars() {
        match ch {
            '&' => out.push_str("&amp;"),
            '<' => out.push_str("&lt;"),
            '>' => out.push_str("&gt;"),
            '"' => out.push_str("&quot;"),
            '\'' => out.push_str("&apos;"),
            c => out.push(c),
        }
    }
    out
}

fn set_launch_agent(on: bool) -> Result<(), String> {
    let path = launch_agent_path().ok_or_else(|| "HOME directory is not set".to_string())?;
    if !on {
        return match std::fs::remove_file(&path) {
            Ok(()) => Ok(()),
            Err(e) if e.kind() == std::io::ErrorKind::NotFound => Ok(()),
            Err(e) => Err(format!("could not remove login item ({e})")),
        };
    }
    let exe = std::env::current_exe().map_err(|e| format!("could not locate executable ({e})"))?;
    let exe_str = exe.to_string_lossy();
    let dir = path.parent().ok_or_else(|| "invalid LaunchAgents path".to_string())?;
    std::fs::create_dir_all(dir).map_err(|e| format!("could not create LaunchAgents folder ({e})"))?;
    let plist = format!(
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n\
         <!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n\
         <plist version=\"1.0\">\n\
         <dict>\n\
         \t<key>Label</key>\n\
         \t<string>{LAUNCH_AGENT_LABEL}</string>\n\
         \t<key>ProgramArguments</key>\n\
         \t<array>\n\
         \t\t<string>{}</string>\n\
         \t</array>\n\
         \t<key>RunAtLoad</key>\n\
         \t<true/>\n\
         \t<key>KeepAlive</key>\n\
         \t<false/>\n\
         \t<key>LimitLoadToSessionType</key>\n\
         \t<string>Aqua</string>\n\
         </dict>\n\
         </plist>\n",
        xml_escape(&exe_str)
    );
    let tmp = path.with_extension("plist.part");
    std::fs::write(&tmp, plist.as_bytes()).map_err(|e| format!("could not write login item ({e})"))?;
    std::fs::rename(&tmp, &path).map_err(|e| {
        let _ = std::fs::remove_file(&tmp);
        format!("could not save login item ({e})")
    })
}

fn service() -> Option<Retained<AnyObject>> {
    let _linked = unsafe { SMAppServiceErrorDomain };
    let cls = AnyClass::get(c"SMAppService")?;
    let svc: Option<Retained<AnyObject>> = unsafe { msg_send![cls, mainAppService] };
    svc
}

pub fn status() -> Status {
    if !is_app_bundle() {
        return if launch_agent_path().is_some_and(|p| p.is_file()) { Status::On } else { Status::Off };
    }
    match raw_status() {
        -1 => Status::Unavailable,
        1 => Status::On,
        2 => Status::NeedsApproval,
        3 => Status::NotFound,
        _ => Status::Off,
    }
}

/// SMAppServiceStatus as macOS reports it: 0 not registered, 1 enabled,
/// 2 requires approval, 3 not found (-1: no SMAppService).
pub fn raw_status() -> isize {
    let Some(svc) = service() else { return -1 };
    unsafe { msg_send![&*svc, status] }
}

pub fn set_enabled(on: bool) -> Result<(), String> {
    if !is_app_bundle() {
        return set_launch_agent(on);
    }
    let svc = service().ok_or_else(|| "login items need macOS 13 or later".to_string())?;
    let mut err: *mut NSError = std::ptr::null_mut();
    let ok: bool = unsafe {
        if on {
            msg_send![&*svc, registerAndReturnError: &mut err]
        } else {
            msg_send![&*svc, unregisterAndReturnError: &mut err]
        }
    };
    if ok {
        return Ok(());
    }
    let why = unsafe { err.as_ref() }.map(|e| e.localizedDescription().to_string()).unwrap_or_else(|| "unknown error".into());
    Err(why)
}

/// System Settings > General > Login Items.
pub fn open_settings() {
    if let Some(cls) = AnyClass::get(c"SMAppService") {
        let _: () = unsafe { msg_send![cls, openSystemSettingsLoginItems] };
    }
}
