#![windows_subsystem = "windows"]
#![allow(non_snake_case, non_camel_case_types, dead_code, static_mut_refs)]
use std::env;
use std::ffi::c_void;
use std::fs;
use std::io::Write;
use std::path::PathBuf;
use std::ptr;
use std::sync::atomic::{AtomicBool, AtomicIsize, Ordering};
use std::time::{Duration, Instant};

// ================= Win32 FFI =================
type BOOL = i32;
type WPARAM = usize;
type LPARAM = isize;
type LRESULT = isize;
type HWND = *mut c_void;
type HDC = *mut c_void;
type HINSTANCE = *mut c_void;
type HGDIOBJ = *mut c_void;
type HMODULE = *mut c_void;
type HHOOK = *mut c_void;
type HANDLE = *mut c_void;
type HKEY = isize;
type LPCWSTR = *const u16;

#[repr(C)]
#[derive(Clone, Copy)]
struct POINT { x: i32, y: i32 }
#[repr(C)]
#[derive(Clone, Copy)]
struct SIZE { cx: i32, cy: i32 }
#[repr(C)]
#[derive(Clone, Copy)]
struct RECT { l: i32, t: i32, r: i32, b: i32 }
#[repr(C)]
struct BLENDFUNCTION { blend_op: u8, blend_flags: u8, source_constant_alpha: u8, alpha_format: u8 }
#[repr(C)]
struct BITMAPINFOHEADER {
    biSize: u32, biWidth: i32, biHeight: i32, biPlanes: u16, biBitCount: u16,
    biCompression: u32, biSizeImage: u32, biXPelsPerMeter: i32, biYPelsPerMeter: i32,
    biClrUsed: u32, biClrImportant: u32,
}
#[repr(C)]
struct BITMAPINFO { bmiHeader: BITMAPINFOHEADER, bmiColors: [u32; 1] }
#[repr(C)]
struct MSG { hwnd: HWND, message: u32, wParam: WPARAM, lParam: LPARAM, time: u32, pt: POINT, lPrivate: u32 }
#[repr(C)]
struct WNDCLASSW {
    style: u32, lpfnWndProc: Option<unsafe extern "system" fn(HWND, u32, WPARAM, LPARAM) -> LRESULT>,
    cbClsExtra: i32, cbWndExtra: i32, hInstance: HINSTANCE, hIcon: *mut c_void, hCursor: *mut c_void,
    hbrBackground: *mut c_void, lpszMenuName: *const u16, lpszClassName: *const u16,
}
#[repr(C)]
struct MSLLHOOKSTRUCT { pt: POINT, mouseData: u32, flags: u32, time: u32, dwExtraInfo: usize }
#[repr(C)]
struct GUITHREADINFO {
    cbSize: u32, flags: u32,
    hwndActive: HWND, hwndFocus: HWND, hwndCapture: HWND,
    hwndMenuOwner: HWND, hwndMoveSize: HWND, hwndCaret: HWND, rcCaret: RECT,
}
#[repr(C)]
struct MONITORINFO { cbSize: u32, rcMonitor: RECT, rcWork: RECT, dwFlags: u32 }
#[repr(C)]
struct PROCESSENTRY32W {
    dwSize: u32, cntUsage: u32, th32ProcessID: u32, th32DefaultHeapID: usize, th32ModuleID: u32,
    cntThreads: u32, th32ParentProcessID: u32, pcPriClassBase: i32, dwFlags: u32, szExeFile: [u16; 260],
}

#[link(name = "user32")]
extern "system" {
    fn RegisterClassW(lpWndClass: *const WNDCLASSW) -> u16;
    fn CreateWindowExW(dwExStyle: u32, lpClassName: LPCWSTR, lpWindowName: LPCWSTR, dwStyle: u32, x: i32, y: i32, nWidth: i32, nHeight: i32, hWndParent: HWND, hMenu: *mut c_void, hInstance: HINSTANCE, lpParam: *mut c_void) -> HWND;
    fn DefWindowProcW(hwnd: HWND, msg: u32, wparam: WPARAM, lparam: LPARAM) -> LRESULT;
    fn PeekMessageW(lpMsg: *mut MSG, hWnd: HWND, wMsgFilterMin: u32, wMsgFilterMax: u32, wRemoveMsg: u32) -> BOOL;
    fn TranslateMessage(lpMsg: *const MSG) -> BOOL;
    fn DispatchMessageW(lpMsg: *const MSG) -> LRESULT;
    fn PostQuitMessage(nExitCode: i32);
    fn PostThreadMessageW(idThread: u32, Msg: u32, wParam: WPARAM, lParam: LPARAM) -> BOOL;
    fn ShowWindow(hWnd: HWND, nCmdShow: i32) -> BOOL;
    fn UpdateLayeredWindow(hwnd: HWND, hdcDst: HDC, pptDst: *const POINT, psize: *const SIZE, hdcSrc: HDC, pptSrc: *const POINT, crKey: u32, pblend: *const BLENDFUNCTION, dwFlags: u32) -> BOOL;
    fn SetWindowsHookExW(idHook: i32, lpfn: Option<unsafe extern "system" fn(i32, WPARAM, LPARAM) -> LRESULT>, hmod: HINSTANCE, dwThreadId: u32) -> HHOOK;
    fn UnhookWindowsHookEx(hhk: HHOOK) -> BOOL;
    fn CallNextHookEx(hhk: HHOOK, nCode: i32, wParam: WPARAM, lParam: LPARAM) -> LRESULT;
    fn GetCursorPos(lpPoint: *mut POINT) -> BOOL;
    fn GetAsyncKeyState(vKey: i32) -> i16;
    fn SetProcessDPIAware() -> BOOL;
    fn GetDC(hwnd: HWND) -> HDC;
    fn ReleaseDC(hwnd: HWND, hdc: HDC) -> i32;
    fn SetSystemCursor(hcur: HANDLE, id: u32) -> BOOL;
    fn LoadCursorW(hInstance: HINSTANCE, lpCursorName: LPCWSTR) -> HANDLE;
    fn LoadImageW(hInst: HINSTANCE, name: LPCWSTR, typ: u32, cx: i32, cy: i32, fuLoad: u32) -> HANDLE;
    fn DestroyCursor(hCursor: HANDLE) -> BOOL;
    fn CreateCursor(hInst: HINSTANCE, xHotSpot: i32, yHotSpot: i32, nWidth: i32, nHeight: i32, pvANDPlane: *const u8, pvXORPlane: *const u8) -> HANDLE;
    fn CopyImage(hImage: HANDLE, uType: u32, cxDesired: i32, cyDesired: i32, fuFlags: u32) -> HANDLE;
    fn SystemParametersInfoW(uiAction: u32, uiParam: u32, pvParam: *mut c_void, fWinIni: u32) -> BOOL;
    fn GetDpiForSystem() -> u32;
    fn GetGUIThreadInfo(idThread: u32, pgui: *mut GUITHREADINFO) -> BOOL;
    fn OpenInputDesktop(dwFlags: u32, fInherit: BOOL, dwDesiredAccess: u32) -> HANDLE;
    fn CloseDesktop(hDesktop: HANDLE) -> BOOL;
    fn GetUserObjectInformationW(hObj: HANDLE, nIndex: i32, pvInfo: *mut u16, nLength: u32, lpnLengthNeeded: *mut u32) -> BOOL;
    fn GetForegroundWindow() -> HWND;
    fn GetClassNameW(hWnd: HWND, lpClassName: *mut u16, nMaxCount: i32) -> i32;
    fn GetWindowRect(hWnd: HWND, lpRect: *mut RECT) -> BOOL;
    fn MonitorFromWindow(hwnd: HWND, dwFlags: u32) -> HANDLE;
    fn GetMonitorInfoW(hMonitor: HANDLE, lpmi: *mut MONITORINFO) -> BOOL;
    fn GetSystemMetrics(nIndex: i32) -> i32;
    fn IsWindowVisible(hWnd: HWND) -> BOOL;
    fn IsWindow(hWnd: HWND) -> BOOL;
    fn SetWindowPos(hWnd: HWND, hWndInsertAfter: isize, X: i32, Y: i32, cx: i32, cy: i32, uFlags: u32) -> BOOL;
    fn EnumWindows(lpEnumFunc: Option<unsafe extern "system" fn(HWND, LPARAM) -> BOOL>, lParam: LPARAM) -> BOOL;
    fn GetWindowThreadProcessId(hWnd: HWND, lpdwProcessId: *mut u32) -> u32;
}
#[link(name = "gdi32")]
extern "system" {
    fn CreateCompatibleDC(hdc: HDC) -> HDC;
    fn CreateDIBSection(hdc: HDC, pbmi: *const BITMAPINFO, usage: u32, ppvBits: *mut *mut c_void, hSection: HANDLE, offset: u32) -> HANDLE;
    fn SelectObject(hdc: HDC, h: HGDIOBJ) -> HGDIOBJ;
    fn DeleteObject(ho: HGDIOBJ) -> BOOL;
    fn DeleteDC(hdc: HDC) -> BOOL;
    fn GetPixel(hdc: HDC, x: i32, y: i32) -> u32;
}
#[link(name = "kernel32")]
extern "system" {
    fn OpenProcess(dwDesiredAccess: u32, bInheritHandle: BOOL, dwProcessId: u32) -> HANDLE;
    fn WaitForSingleObject(hHandle: HANDLE, dwMilliseconds: u32) -> u32;
    fn CloseHandle(hObject: HANDLE) -> BOOL;
    fn QueryFullProcessImageNameW(hProcess: HANDLE, dwFlags: u32, lpExeName: *mut u16, lpdwSize: *mut u32) -> BOOL;
    fn GetCurrentThreadId() -> u32;
    fn GetCurrentProcessId() -> u32;
    fn GetTickCount64() -> u64;
    fn ExpandEnvironmentStringsW(lpSrc: LPCWSTR, lpDst: *mut u16, nSize: u32) -> u32;
    fn GetModuleHandleW(lpModuleName: LPCWSTR) -> HMODULE;
    fn K32GetProcessMemoryInfo(hProcess: HANDLE, ppsmemCounters: *mut Pmc, cb: u32) -> BOOL;
    fn GetCurrentProcess() -> HANDLE;
    fn CreateToolhelp32Snapshot(dwFlags: u32, th32ProcessID: u32) -> HANDLE;
    fn Process32FirstW(hSnapshot: HANDLE, lppe: *mut PROCESSENTRY32W) -> BOOL;
    fn Process32NextW(hSnapshot: HANDLE, lppe: *mut PROCESSENTRY32W) -> BOOL;
}
#[link(name = "advapi32")]
extern "system" {
    fn RegOpenKeyExW(hKey: HKEY, lpSubKey: LPCWSTR, ulOptions: u32, samDesired: u32, phkResult: *mut HKEY) -> i32;
    fn RegQueryValueExW(hKey: HKEY, lpValueName: LPCWSTR, lpReserved: *mut u32, lpType: *mut u32, lpData: *mut u8, lpcbData: *mut u32) -> i32;
    fn RegCloseKey(hKey: HKEY) -> i32;
}
#[link(name = "wtsapi32")]
extern "system" {
    fn WTSRegisterSessionNotification(hWnd: HWND, dwFlags: u32) -> BOOL;
    fn WTSQuerySessionInformationW(hServer: HANDLE, SessionId: u32, WTSInfoClass: u32, ppBuffer: *mut *mut u16, pBytesReturned: *mut u32) -> BOOL;
    fn WTSFreeMemory(pMemory: *mut c_void);
}
#[link(name = "winmm")]
extern "system" {
    fn timeBeginPeriod(uPeriod: u32) -> u32;
}

fn wide(s: &str) -> Vec<u16> { let mut v: Vec<u16> = s.encode_utf16().collect(); v.push(0); v }

// ================= Logging =================
struct Logger { path: Option<PathBuf>, t0: Instant }
impl Logger {
    fn new(path: Option<PathBuf>) -> Self { Logger { path, t0: Instant::now() } }
    fn log(&self, s: &str) {
        if let Some(ref p) = self.path {
            if let Ok(mut f) = fs::OpenOptions::new().create(true).append(true).open(p) {
                let _ = writeln!(f, "[{:>7}ms] {}", self.t0.elapsed().as_millis(), s);
            }
        }
    }
}

// ================= Registry helpers =================
fn reg_str(subkey: &str, name: &str) -> Option<String> {
    unsafe {
        let mut hk: HKEY = 0;
        if RegOpenKeyExW(0x80000001u64 as HKEY, wide(subkey).as_ptr(), 0, 0x20019, &mut hk) != 0 { return None; }
        let nw = wide(name);
        let mut ty: u32 = 0;
        let mut sz: u32 = 0;
        let rc = RegQueryValueExW(hk, nw.as_ptr(), ptr::null_mut(), &mut ty, ptr::null_mut(), &mut sz);
        if rc != 0 || sz == 0 { RegCloseKey(hk); return None; }
        let mut buf = vec![0u8; sz as usize + 2];
        let mut sz2 = sz;
        let rc2 = RegQueryValueExW(hk, nw.as_ptr(), ptr::null_mut(), &mut ty, buf.as_mut_ptr(), &mut sz2);
        RegCloseKey(hk);
        if rc2 != 0 { return None; }
        if ty == 1 || ty == 2 { // REG_SZ / REG_EXPAND_SZ
            let u16s: Vec<u16> = buf[..sz2 as usize].chunks_exact(2).map(|c| u16::from_le_bytes([c[0], c[1]])).collect();
            let end = u16s.iter().position(|&c| c == 0).unwrap_or(u16s.len());
            let s = String::from_utf16_lossy(&u16s[..end]);
            if ty == 2 {
                return Some(expand_env(&s));
            }
            return Some(s);
        }
        None
    }
}
fn reg_dword(subkey: &str, name: &str) -> Option<u32> {
    unsafe {
        let mut hk: HKEY = 0;
        if RegOpenKeyExW(0x80000001u64 as HKEY, wide(subkey).as_ptr(), 0, 0x20019, &mut hk) != 0 { return None; }
        let nw = wide(name);
        let mut ty: u32 = 0;
        let mut d: u32 = 0;
        let mut sz: u32 = 4;
        let rc = RegQueryValueExW(hk, nw.as_ptr(), ptr::null_mut(), &mut ty, &mut d as *mut u32 as *mut u8, &mut sz);
        RegCloseKey(hk);
        if rc == 0 && ty == 4 { Some(d) } else { None }
    }
}
fn expand_env(s: &str) -> String {
    unsafe {
        let src = wide(s);
        let need = ExpandEnvironmentStringsW(src.as_ptr(), ptr::null_mut(), 0);
        if need == 0 { return s.to_string(); }
        let mut buf = vec![0u16; need as usize + 2];
        let n = ExpandEnvironmentStringsW(src.as_ptr(), buf.as_mut_ptr(), buf.len() as u32);
        if n == 0 { return s.to_string(); }
        let end = buf.iter().position(|&c| c == 0).unwrap_or(buf.len());
        String::from_utf16_lossy(&buf[..end])
    }
}

// ================= Cursor hider (ported from CatCursor CursorHider) =================
const ROLES: [&str; 17] = ["Arrow", "Help", "AppStarting", "Wait", "Crosshair", "IBeam", "NWPen", "No", "SizeNS", "SizeWE", "SizeNWSE", "SizeNESW", "SizeAll", "UpArrow", "Hand", "Pin", "Person"];
const OCR: [u32; 17] = [32512, 32651, 32650, 32514, 32515, 32513, 32631, 32648, 32645, 32644, 32642, 32643, 32646, 32516, 32649, 32671, 32672];

fn dpi_bucket() -> f64 {
    let dpi = unsafe { GetDpiForSystem() };
    if dpi >= 384 { 4.0 } else if dpi >= 288 { 3.0 } else if dpi >= 192 { 2.0 } else if dpi >= 144 { 1.5 } else { 1.0 }
}

fn hide_all_quiet() -> i32 {
    unsafe {
        let andp = [0xFFu8; 128];
        let xorp = [0u8; 128];
        let mut ok = 0;
        for i in 0..OCR.len() {
            let h = CreateCursor(ptr::null_mut(), 0, 0, 32, 32, andp.as_ptr(), xorp.as_ptr());
            if h.is_null() { continue; }
            if SetSystemCursor(h, OCR[i]) != 0 { ok += 1; } else { DestroyCursor(h); }
        }
        ok
    }
}

fn hide_all(log: &Logger) -> i32 {
    let ok = hide_all_quiet();
    log.log(&format!("cursor hidden ({}/{} blank)", ok, OCR.len()));
    ok
}

fn restore_all(log: &Logger) -> i32 {
    unsafe {
        let base_px = reg_dword("Control Panel\\Cursors", "CursorBaseSize").unwrap_or(32).clamp(16, 512) as f64;
        let target = (base_px * dpi_bucket()).round() as i32;
        SystemParametersInfoW(0x0057, 0, ptr::null_mut(), 0);
        let mut ok = 0;
        let user32 = GetModuleHandleW(wide("user32.dll").as_ptr());
        for i in 0..ROLES.len() {
            let p = reg_str("Control Panel\\Cursors", ROLES[i]).unwrap_or_default();
            let mut h: HANDLE = ptr::null_mut();
            if !p.is_empty() && std::path::Path::new(&p).exists() {
                let pw = wide(&p);
                h = LoadImageW(ptr::null_mut(), pw.as_ptr(), 2, target, target, 0x10);
            }
            if h.is_null() {
                let stock = if !user32.is_null() { LoadCursorW(user32, OCR[i] as usize as LPCWSTR) } else { ptr::null_mut() };
                if !stock.is_null() { h = CopyImage(stock, 2, 0, 0, 0); }
            }
            if h.is_null() { continue; }
            if SetSystemCursor(h, OCR[i]) != 0 { ok += 1; } else { DestroyCursor(h); }
        }
        log.log(&format!("cursor restored ({}/{} roles @ {}px)", ok, ROLES.len(), target));
        ok
    }
}

fn is_default_desktop() -> bool {
    unsafe {
        let h = OpenInputDesktop(0, 0, 0x0001);
        if h.is_null() { return false; }
        let mut buf = [0u16; 256];
        let mut need: u32 = 0;
        let r = GetUserObjectInformationW(h, 2, buf.as_mut_ptr(), 512, &mut need);
        CloseDesktop(h);
        if r == 0 { return false; }
        let end = buf.iter().position(|&c| c == 0).unwrap_or(buf.len());
        let name = String::from_utf16_lossy(&buf[..end]);
        name.eq_ignore_ascii_case("Default")
    }
}

fn is_lock_app_running() -> bool {
    unsafe {
        let snap = CreateToolhelp32Snapshot(0x2, 0);
        if snap.is_null() || snap == (-1isize as *mut c_void) { return false; }
        let mut pe: PROCESSENTRY32W = std::mem::zeroed();
        pe.dwSize = std::mem::size_of::<PROCESSENTRY32W>() as u32;
        let mut found = false;
        if Process32FirstW(snap, &mut pe) != 0 {
            loop {
                let end = pe.szExeFile.iter().position(|&c| c == 0).unwrap_or(260);
                let name = String::from_utf16_lossy(&pe.szExeFile[..end]);
                if name.eq_ignore_ascii_case("LockApp.exe") || name.eq_ignore_ascii_case("LogonUI.exe") { found = true; break; }
                if Process32NextW(snap, &mut pe) == 0 { break; }
            }
        }
        CloseHandle(snap);
        found
    }
}

fn wts_session_locked() -> bool {
    unsafe {
        let mut buf: *mut u16 = ptr::null_mut();
        let mut bytes: u32 = 0;
        // WTSSessionInfoEx = 25, WTS_CURRENT_SESSION = -1
        if WTSQuerySessionInformationW(ptr::null_mut(), 0xFFFFFFFF, 25, &mut buf, &mut bytes) == 0 || buf.is_null() { return false; }
        let mut locked = false;
        if bytes >= 16 {
            let level = *(buf as *const u32);
            if level == 1 {
                let flags = *((buf as *const u8).add(12) as *const u32);
                locked = flags == 1; // WTS_SESSIONSTATE_LOCK
            }
        }
        WTSFreeMemory(buf as *mut c_void);
        locked
    }
}

fn is_fullscreen_foreground() -> bool {
    unsafe {
        let hwnd = GetForegroundWindow();
        if hwnd.is_null() || IsWindowVisible(hwnd) == 0 { return false; }
        let mut cls = [0u16; 128];
        let n = GetClassNameW(hwnd, cls.as_mut_ptr(), 128);
        if n > 0 {
            let c = String::from_utf16_lossy(&cls[..n as usize]);
            if c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Windows.UI.Core.CoreWindow" { return false; }
        }
        let mut wr = RECT { l: 0, t: 0, r: 0, b: 0 };
        if GetWindowRect(hwnd, &mut wr) == 0 { return false; }
        let mon = MonitorFromWindow(hwnd, 2);
        if mon.is_null() { return false; }
        let mut mi = MONITORINFO { cbSize: std::mem::size_of::<MONITORINFO>() as u32, rcMonitor: RECT { l: 0, t: 0, r: 0, b: 0 }, rcWork: RECT { l: 0, t: 0, r: 0, b: 0 }, dwFlags: 0 };
        if GetMonitorInfoW(mon, &mut mi) == 0 { return false; }
        let m = mi.rcMonitor;
        (wr.l <= m.l + 2) && (wr.t <= m.t + 2) && (wr.r >= m.r - 2) && (wr.b >= m.b - 2)
    }
}

// ================= Menu / shell overlay detection =================
static MENU_POPUP_HWND: AtomicIsize = AtomicIsize::new(0);
unsafe extern "system" fn enum_popup_menu_cb(hwnd: HWND, _lparam: LPARAM) -> BOOL {
    if IsWindowVisible(hwnd) == 0 { return 1; }
    let mut cls = [0u16; 64];
    let n = GetClassNameW(hwnd, cls.as_mut_ptr(), 64);
    if n == 6 && cls[..6] == [35u16, 51, 50, 55, 54, 56] {
        MENU_POPUP_HWND.store(hwnd as isize, Ordering::Relaxed);
        return 0;
    }
    1
}
fn find_visible_popup_menu() -> Option<HWND> {
    MENU_POPUP_HWND.store(0, Ordering::Relaxed);
    unsafe { EnumWindows(Some(enum_popup_menu_cb), 0); }
    let v = MENU_POPUP_HWND.load(Ordering::Relaxed);
    if v != 0 { Some(v as HWND) } else { None }
}
fn shell_overlay_foreground() -> bool {
    unsafe {
        let fg = GetForegroundWindow();
        if fg.is_null() || IsWindowVisible(fg) == 0 { return false; }
        let mut pid = 0u32;
        GetWindowThreadProcessId(fg, &mut pid);
        if pid == 0 { return false; }
        let h = OpenProcess(0x1000, 0, pid);
        if h.is_null() { return false; }
        let mut buf = [0u16; 520];
        let mut sz = buf.len() as u32;
        let ok = QueryFullProcessImageNameW(h, 0, buf.as_mut_ptr(), &mut sz);
        CloseHandle(h);
        if ok == 0 || sz == 0 { return false; }
        let path = String::from_utf16_lossy(&buf[..sz as usize]);
        let base = path.rsplit(|c| c == '\\' || c == '/').next().unwrap_or("").to_ascii_lowercase();
        matches!(base.as_str(),
            "startmenuexperiencehost.exe" | "shellexperiencehost.exe" | "searchhost.exe" |
            "shellhost.exe" | "textinputhost.exe" | "lockapp.exe" | "searchapp.exe" | "cortana.exe")
    }
}

// ================= Input hook queue =================
#[derive(Clone, Copy)]
struct RawEv { kind: u32, x: i32, y: i32, data: i32, t: u64 }
const EV0: RawEv = RawEv { kind: 0, x: 0, y: 0, data: 0, t: 0 };
static mut EVQ: [RawEv; 128] = [EV0; 128];
static mut EVN: usize = 0;
static EV_LOCK: AtomicBool = AtomicBool::new(false);
fn ev_lock() { while EV_LOCK.compare_exchange(false, true, Ordering::AcqRel, Ordering::Acquire).is_err() { std::hint::spin_loop(); } }
fn ev_unlock() { EV_LOCK.store(false, Ordering::Release); }

unsafe extern "system" fn mouse_hook(code: i32, wparam: WPARAM, lparam: LPARAM) -> LRESULT {
    if code >= 0 {
        let msg = wparam as u32;
        let info = &*(lparam as *const MSLLHOOKSTRUCT);
        let kind = match msg {
            0x0201 => Some(1u32), // LBUTTONDOWN
            0x0202 => Some(2u32), // LBUTTONUP
            0x0204 => Some(3u32), // RBUTTONDOWN
            0x0207 => Some(6u32), // MBUTTONDOWN
            0x020A => Some(4u32), // MOUSEWHEEL
            0x020E => Some(5u32), // MOUSEHWHEEL
            _ => None,
        };
        if let Some(k) = kind {
            ev_lock();
            if (EVN) < 128 {
                let data = if k == 4 || k == 5 { ((info.mouseData >> 16) as u16 as i16) as i32 } else { 0 };
                EVQ[EVN] = RawEv { kind: k, x: info.pt.x, y: info.pt.y, data, t: GetTickCount64() };
                EVN += 1;
            }
            ev_unlock();
        }
    }
    CallNextHookEx(ptr::null_mut(), code, wparam, lparam)
}

static mut LOCK_SUSPENDED: bool = false;

unsafe extern "system" fn wnd_proc(hwnd: HWND, msg: u32, wparam: WPARAM, lparam: LPARAM) -> LRESULT {
    if msg == 0x02B1 { // WM_WTSSESSION_CHANGE
        let ev = wparam as u32;
        if ev == 0x7 { LOCK_SUSPENDED = true; }        // WTS_SESSION_LOCK
        else if ev == 0x8 { LOCK_SUSPENDED = false; } // WTS_SESSION_UNLOCK
        return 0;
    }
    if msg == 0x0002 { PostQuitMessage(0); return 0; }
    DefWindowProcW(hwnd, msg, wparam, lparam)
}

// ================= tiny-skia rasterizer =================
#[derive(Clone, Copy)]
enum Cmd { M(f32, f32), L(f32, f32), Q(f32, f32, f32, f32), C(f32, f32, f32, f32, f32, f32), Z }

fn build_path(cmds: &[Cmd]) -> Option<tiny_skia::Path> {
    let mut pb = tiny_skia::PathBuilder::new();
    let mut any = false;
    for c in cmds {
        match *c {
            Cmd::M(x, y) => { pb.move_to(x, y); any = true; }
            Cmd::L(x, y) => { pb.line_to(x, y); any = true; }
            Cmd::Q(cx, cy, x, y) => { pb.quad_to(cx, cy, x, y); any = true; }
            Cmd::C(a, b, c2, d, e, f) => { pb.cubic_to(a, b, c2, d, e, f); any = true; }
            Cmd::Z => { pb.close(); }
        }
    }
    if !any { return None; }
    pb.finish()
}
fn paint_rgba(r: u8, g: u8, b: u8, a: f32) -> tiny_skia::Paint<'static> {
    let a8 = (a.clamp(0.0, 1.0) * 255.0).round() as u8;
    let mut p = tiny_skia::Paint::default();
    p.set_color_rgba8(r, g, b, a8);
    p.anti_alias = true;
    p
}
fn parse_cap(s: &str) -> tiny_skia::LineCap {
    match s { "round" => tiny_skia::LineCap::Round, "square" => tiny_skia::LineCap::Square, _ => tiny_skia::LineCap::Butt }
}
fn parse_join(s: &str) -> tiny_skia::LineJoin {
    match s { "round" => tiny_skia::LineJoin::Round, "bevel" => tiny_skia::LineJoin::Bevel, _ => tiny_skia::LineJoin::Miter }
}
fn nf<'a>(it: &mut impl Iterator<Item = &'a str>) -> f32 {
    it.next().and_then(|s| s.parse::<f32>().ok()).unwrap_or(0.0)
}

struct Atlas { pixmap: tiny_skia::Pixmap, cols: u32, rows: u32 }

fn blit_atlas(dst: &mut tiny_skia::Pixmap, src: &tiny_skia::Pixmap, sx0: f32, sy0: f32, sw: f32, sh: f32, cx: f32, cy: f32, dw: f32, dh: f32, alpha: f32, rot: f32) {
    if dw <= 0.0 || dh <= 0.0 || alpha <= 0.0 { return; }
    let (dw_px, dh_px) = (dst.width() as i32, dst.height() as i32);
    let (sw_px, sh_px) = (src.width() as i32, src.height() as i32);
    if sw_px <= 0 || sh_px <= 0 { return; }
    let (sin_a, cos_a) = rot.sin_cos();
    let rad = ((dw * dw + dh * dh).sqrt() * 0.5).ceil() as i32 + 1;
    let x0 = ((cx as i32) - rad).max(0);
    let x1 = ((cx as i32) + rad).min(dw_px - 1);
    let y0 = ((cy as i32) - rad).max(0);
    let y1 = ((cy as i32) + rad).min(dh_px - 1);
    let a_mul = alpha.clamp(0.0, 1.0);
    let max_sx = (sx0 + sw) as i32 - 1; let max_sy = (sy0 + sh) as i32 - 1;
    let src_data = src.data();
    let dst_data = dst.data_mut();
    for py in y0..=y1 {
        for px in x0..=x1 {
            let dx = px as f32 + 0.5 - cx;
            let dy = py as f32 + 0.5 - cy;
            let lx = dx * cos_a + dy * sin_a;
            let ly = -dx * sin_a + dy * cos_a;
            let u = (lx / dw + 0.5) * sw;
            let v = (ly / dh + 0.5) * sh;
            if u < 0.0 || v < 0.0 || u >= sw || v >= sh { continue; }
            let fu = (sx0 + u - 0.5).max(sx0).min(max_sx as f32);
            let fv = (sy0 + v - 0.5).max(sy0).min(max_sy as f32);
            let xi = fu.floor() as i32; let yi = fv.floor() as i32;
            let tx = fu - xi as f32; let ty = fv - yi as f32;
            let xi0 = xi.clamp(0, sw_px - 1); let yi0 = yi.clamp(0, sh_px - 1);
            let xi1 = (xi + 1).clamp(0, sw_px - 1).min(max_sx).max(0);
            let yi1 = (yi + 1).clamp(0, sh_px - 1).min(max_sy).max(0);
            let xi0 = xi0.min(max_sx).max(0); let yi0 = yi0.min(max_sy).max(0);
            let i00 = ((yi0 * sw_px + xi0) * 4) as usize;
            let i10 = ((yi0 * sw_px + xi1) * 4) as usize;
            let i01 = ((yi1 * sw_px + xi0) * 4) as usize;
            let i11 = ((yi1 * sw_px + xi1) * 4) as usize;
            let w00 = (1.0 - tx) * (1.0 - ty); let w10 = tx * (1.0 - ty);
            let w01 = (1.0 - tx) * ty; let w11 = tx * ty;
            let sa = (src_data[i00 + 3] as f32 * w00 + src_data[i10 + 3] as f32 * w10 + src_data[i01 + 3] as f32 * w01 + src_data[i11 + 3] as f32 * w11) / 255.0 * a_mul;
            if sa <= 0.002 { continue; }
            let di = ((py * dw_px + px) * 4) as usize;
            for ch in 0..3 {
                let sv = src_data[i00 + ch] as f32 * w00 + src_data[i10 + ch] as f32 * w10 + src_data[i01 + ch] as f32 * w01 + src_data[i11 + ch] as f32 * w11;
                let dv = dst_data[di + ch] as f32;
                dst_data[di + ch] = (sv * a_mul + dv * (1.0 - sa)).min(255.0) as u8;
            }
            let da = dst_data[di + 3] as f32;
            dst_data[di + 3] = ((src_data[i00 + 3] as f32 * w00 + src_data[i10 + 3] as f32 * w10 + src_data[i01 + 3] as f32 * w01 + src_data[i11 + 3] as f32 * w11) * a_mul + da * (1.0 - sa)).min(255.0) as u8;
        }
    }
}

fn draw_sprite_pm(dst: &mut tiny_skia::Pixmap, src: &tiny_skia::Pixmap, idx: i32, cx: f32, cy: f32, dw: f32, dh: f32, alpha: f32, rot: f32, cols: u32, rows: u32) {
    if cols == 0 || rows == 0 { return; }
    let total = (cols * rows) as i32;
    if total <= 0 { return; }
    let fi = ((idx % total) + total) % total;
    let fw = src.width() / cols; let fh = src.height() / rows;
    if fw < 2 || fh < 2 { return; }
    let fc = (fi % cols as i32) as u32; let fr = (fi / cols as i32) as u32;
    blit_atlas(dst, src, (fc * fw) as f32, (fr * fh) as f32, fw as f32, fh as f32, cx, cy, dw, dh, alpha, rot);
}

fn smooth01(t: f32) -> f32 { let c = t.clamp(0.0, 1.0); c * c * (3.0 - 2.0 * c) }

// Deformable sprite (opcode 17): N2 live-art rig — wing flap / fold, hair & skirt secondary sway, body bend.
fn draw_warp_pm(dst: &mut tiny_skia::Pixmap, src: &tiny_skia::Pixmap, idx: i32, cx: f32, cy: f32, dw: f32, dh: f32, alpha: f32, rot: f32, cols: u32, rows: u32, flap: f32, sweep: f32, wing_open: f32, sway: f32, sway_phase: f32, skirt: f32, skirt_phase: f32, bend: f32) {
    if cols == 0 || rows == 0 || dw <= 0.0 || dh <= 0.0 || alpha <= 0.0 { return; }
    let total = (cols * rows) as i32;
    if total <= 0 { return; }
    let fi = ((idx % total) + total) % total;
    let fw = src.width() / cols; let fh = src.height() / rows;
    if fw < 2 || fh < 2 { return; }
    let (sw_px, sh_px) = (src.width() as i32, src.height() as i32);
    let fc = (fi % cols as i32) as u32; let fr = (fi / cols as i32) as u32;
    let sx0 = (fc * fw) as f32; let sy0 = (fr * fh) as f32;
    let (sw, sh) = (fw as f32, fh as f32);
    let (dw_px, dh_px) = (dst.width() as i32, dst.height() as i32);
    let (sin_a, cos_a) = rot.sin_cos();
    let rad = ((dw * dw + dh * dh).sqrt() * 0.5).ceil() as i32 + 12 + (dw * 0.10) as i32;
    let x0 = ((cx as i32) - rad).max(0);
    let x1 = ((cx as i32) + rad).min(dw_px - 1);
    let y0 = ((cy as i32) - rad).max(0);
    let y1 = ((cy as i32) + rad).min(dh_px - 1);
    let a_mul = alpha.clamp(0.0, 1.0);
    let max_sx = (sx0 + sw) as i32 - 1; let max_sy = (sy0 + sh) as i32 - 1;
    let src_data = src.data();
    let dst_data = dst.data_mut();
    let fold = (1.0 - wing_open).clamp(0.0, 1.0);
    for py in y0..=y1 {
        for px in x0..=x1 {
            let dx = px as f32 + 0.5 - cx;
            let dy = py as f32 + 0.5 - cy;
            let lx = dx * cos_a + dy * sin_a;
            let ly = -dx * sin_a + dy * cos_a;
            let u = lx * 2.0 / dw;
            let v = ly * 2.0 / dh;
            if u < -1.45 || u > 1.45 || v < -1.45 || v > 1.45 { continue; }
            let au = u.abs();
            let sgn = if u >= 0.0 { 1.0 } else { -1.0 };
            let swu = smooth01((au - 0.18) / 0.44);
            let swv = smooth01((0.20 - v) / 0.55);
            let wing_w = swu * swv;
            let lw = smooth01((v - 0.02) / 0.80);
            let hem = smooth01((v - 0.35) / 0.55);
            let du_w = sgn * wing_w * (flap * 0.55 + sweep + fold * 0.42);
            let dv_w = -wing_w * (flap + fold * 0.10);
            let du_s = sway * lw * (sway_phase + v * 1.8 + sgn * 0.5).sin();
            let du_k = skirt * hem * (skirt_phase + u * 2.6).sin();
            let us = u + du_w + du_s + du_k + bend * v;
            let vs = v + dv_w;
            if us < -1.0 || us > 1.0 || vs < -1.0 || vs > 1.0 { continue; }
            let uu = (us * 0.5 + 0.5) * sw;
            let vv = (vs * 0.5 + 0.5) * sh;
            if uu < 0.0 || vv < 0.0 || uu >= sw || vv >= sh { continue; }
            let fu = (sx0 + uu - 0.5).max(sx0).min(max_sx as f32);
            let fv = (sy0 + vv - 0.5).max(sy0).min(max_sy as f32);
            let xi = fu.floor() as i32; let yi = fv.floor() as i32;
            let tx = fu - xi as f32; let ty = fv - yi as f32;
            let xi0 = xi.clamp(0, sw_px - 1).min(max_sx).max(0);
            let yi0 = yi.clamp(0, sh_px - 1).min(max_sy).max(0);
            let xi1 = (xi + 1).clamp(0, sw_px - 1).min(max_sx).max(0);
            let yi1 = (yi + 1).clamp(0, sh_px - 1).min(max_sy).max(0);
            let i00 = ((yi0 * sw_px + xi0) * 4) as usize;
            let i10 = ((yi0 * sw_px + xi1) * 4) as usize;
            let i01 = ((yi1 * sw_px + xi0) * 4) as usize;
            let i11 = ((yi1 * sw_px + xi1) * 4) as usize;
            let w00 = (1.0 - tx) * (1.0 - ty); let w10 = tx * (1.0 - ty);
            let w01 = (1.0 - tx) * ty; let w11 = tx * ty;
            let sa = (src_data[i00 + 3] as f32 * w00 + src_data[i10 + 3] as f32 * w10 + src_data[i01 + 3] as f32 * w01 + src_data[i11 + 3] as f32 * w11) / 255.0 * a_mul;
            if sa <= 0.002 { continue; }
            let di = ((py * dw_px + px) * 4) as usize;
            for ch in 0..3 {
                let sv = src_data[i00 + ch] as f32 * w00 + src_data[i10 + ch] as f32 * w10 + src_data[i01 + ch] as f32 * w01 + src_data[i11 + ch] as f32 * w11;
                let dv = dst_data[di + ch] as f32;
                dst_data[di + ch] = (sv * a_mul + dv * (1.0 - sa)).min(255.0) as u8;
            }
            let da = dst_data[di + 3] as f32;
            dst_data[di + 3] = ((src_data[i00 + 3] as f32 * w00 + src_data[i10 + 3] as f32 * w10 + src_data[i01 + 3] as f32 * w01 + src_data[i11 + 3] as f32 * w11) * a_mul + da * (1.0 - sa)).min(255.0) as u8;
        }
    }
}

// 18=warped sprite + soft puppet-warp limb parts (N2 fairy v4): same base warp as 17, then each part
// (pu,pv,ru,rv,ang,du,dv) rotates/offsets a soft elliptical region around its pivot in screen space.
fn draw_limb_pm(dst: &mut tiny_skia::Pixmap, src: &tiny_skia::Pixmap, idx: i32, cx: f32, cy: f32, dw: f32, dh: f32, alpha: f32, rot: f32, cols: u32, rows: u32, flap: f32, sweep: f32, wing_open: f32, sway: f32, sway_phase: f32, skirt: f32, skirt_phase: f32, bend: f32, parts: &[f32]) {
    if cols == 0 || rows == 0 || dw <= 0.0 || dh <= 0.0 || alpha <= 0.0 { return; }
    let total = (cols * rows) as i32;
    if total <= 0 { return; }
    let fi = ((idx % total) + total) % total;
    let fw = src.width() / cols; let fh = src.height() / rows;
    if fw < 2 || fh < 2 { return; }
    let (sw_px, sh_px) = (src.width() as i32, src.height() as i32);
    let fc = (fi % cols as i32) as u32; let fr = (fi / cols as i32) as u32;
    let sx0 = (fc * fw) as f32; let sy0 = (fr * fh) as f32;
    let (sw, sh) = (fw as f32, fh as f32);
    let (dw_px, dh_px) = (dst.width() as i32, dst.height() as i32);
    let (sin_a, cos_a) = rot.sin_cos();
    let rad = ((dw * dw + dh * dh).sqrt() * 0.5).ceil() as i32 + 12 + (dw * 0.16) as i32;
    let x0 = ((cx as i32) - rad).max(0);
    let x1 = ((cx as i32) + rad).min(dw_px - 1);
    let y0 = ((cy as i32) - rad).max(0);
    let y1 = ((cy as i32) + rad).min(dh_px - 1);
    let a_mul = alpha.clamp(0.0, 1.0);
    let max_sx = (sx0 + sw) as i32 - 1; let max_sy = (sy0 + sh) as i32 - 1;
    let src_data = src.data();
    let dst_data = dst.data_mut();
    let fold = (1.0 - wing_open).clamp(0.0, 1.0);
    let np = parts.len() / 9;
    for py in y0..=y1 {
        for px in x0..=x1 {
            let dx = px as f32 + 0.5 - cx;
            let dy = py as f32 + 0.5 - cy;
            let lx = dx * cos_a + dy * sin_a;
            let ly = -dx * sin_a + dy * cos_a;
            let mut u = lx * 2.0 / dw;
            let mut v = ly * 2.0 / dh;
            if u < -1.75 || u > 1.75 || v < -1.75 || v > 1.75 { continue; }
            for pi in 0..np {
                let b = pi * 9;
                let cu = parts[b]; let cv = parts[b + 1];
                let ru = parts[b + 2].max(0.001); let rv = parts[b + 3].max(0.001);
                let pu = parts[b + 4]; let pv = parts[b + 5];
                let ang = parts[b + 6]; let du = parts[b + 7]; let dv = parts[b + 8];
                let ax = (u - cu) / ru; let ay = (v - cv) / rv;
                let rr = (ax * ax + ay * ay).sqrt();
                if rr < 1.0 {
                    let w = smooth01((1.0 - rr) / 0.55);
                    if w > 0.001 {
                        let th = -ang * w;
                        let (s, c) = th.sin_cos();
                        let ex = u - pu; let ey = v - pv;
                        u = pu + ex * c - ey * s - du * w;
                        v = pv + ex * s + ey * c - dv * w;
                    }
                }
            }
            let au = u.abs();
            let sgn = if u >= 0.0 { 1.0 } else { -1.0 };
            let swu = smooth01((au - 0.18) / 0.44);
            let swv = smooth01((0.20 - v) / 0.55);
            let wing_w = swu * swv;
            let lw = smooth01((v - 0.02) / 0.80);
            let hem = smooth01((v - 0.35) / 0.55);
            let du_w = sgn * wing_w * (flap * 0.55 + sweep + fold * 0.42);
            let dv_w = -wing_w * (flap + fold * 0.10);
            let du_s = sway * lw * (sway_phase + v * 1.8 + sgn * 0.5).sin();
            let du_k = skirt * hem * (skirt_phase + u * 2.6).sin();
            let us = u + du_w + du_s + du_k + bend * v;
            let vs = v + dv_w;
            if us < -1.0 || us > 1.0 || vs < -1.0 || vs > 1.0 { continue; }
            let uu = (us * 0.5 + 0.5) * sw;
            let vv = (vs * 0.5 + 0.5) * sh;
            if uu < 0.0 || vv < 0.0 || uu >= sw || vv >= sh { continue; }
            let fu = (sx0 + uu - 0.5).max(sx0).min(max_sx as f32);
            let fv = (sy0 + vv - 0.5).max(sy0).min(max_sy as f32);
            let xi = fu.floor() as i32; let yi = fv.floor() as i32;
            let tx = fu - xi as f32; let ty = fv - yi as f32;
            let xi0 = xi.clamp(0, sw_px - 1).min(max_sx).max(0);
            let yi0 = yi.clamp(0, sh_px - 1).min(max_sy).max(0);
            let xi1 = (xi + 1).clamp(0, sw_px - 1).min(max_sx).max(0);
            let yi1 = (yi + 1).clamp(0, sh_px - 1).min(max_sy).max(0);
            let i00 = ((yi0 * sw_px + xi0) * 4) as usize;
            let i10 = ((yi0 * sw_px + xi1) * 4) as usize;
            let i01 = ((yi1 * sw_px + xi0) * 4) as usize;
            let i11 = ((yi1 * sw_px + xi1) * 4) as usize;
            let w00 = (1.0 - tx) * (1.0 - ty); let w10 = tx * (1.0 - ty);
            let w01 = (1.0 - tx) * ty; let w11 = tx * ty;
            let sa = (src_data[i00 + 3] as f32 * w00 + src_data[i10 + 3] as f32 * w10 + src_data[i01 + 3] as f32 * w01 + src_data[i11 + 3] as f32 * w11) / 255.0 * a_mul;
            if sa <= 0.002 { continue; }
            let di = ((py * dw_px + px) * 4) as usize;
            for ch in 0..3 {
                let sv = src_data[i00 + ch] as f32 * w00 + src_data[i10 + ch] as f32 * w10 + src_data[i01 + ch] as f32 * w01 + src_data[i11 + ch] as f32 * w11;
                let dv = dst_data[di + ch] as f32;
                dst_data[di + ch] = (sv * a_mul + dv * (1.0 - sa)).min(255.0) as u8;
            }
            let da = dst_data[di + 3] as f32;
            dst_data[di + 3] = ((src_data[i00 + 3] as f32 * w00 + src_data[i10 + 3] as f32 * w10 + src_data[i01 + 3] as f32 * w01 + src_data[i11 + 3] as f32 * w11) * a_mul + da * (1.0 - sa)).min(255.0) as u8;
        }
    }
}

struct Raster {
    pixmap: tiny_skia::Pixmap,
    zbuf: Vec<f32>,
    atlas: Option<Atlas>,
    cmds: Vec<Cmd>,
    path_cache: Option<tiny_skia::Path>,
    path_dirty: bool,
    bgra: Vec<u8>,
    clip: Option<tiny_skia::Mask>,
    clip_stack: Vec<Option<tiny_skia::Mask>>,
    scratch: Option<tiny_skia::Pixmap>,
    ss: u32,
    out_w: u32,
    out_h: u32,
}
impl Raster {
    fn new(w: u32, h: u32) -> Self { Self::new_ss(w, h, 1) }
    fn new_ss(w: u32, h: u32, ss: u32) -> Self {
        let ss = ss.max(1);
        let ow = w.max(1); let oh = h.max(1);
        Raster { pixmap: tiny_skia::Pixmap::new(ow * ss, oh * ss).unwrap(), zbuf: Vec::new(), atlas: None, cmds: Vec::with_capacity(4096), path_cache: None, path_dirty: true, bgra: Vec::new(), clip: None, clip_stack: Vec::new(), scratch: None, ss, out_w: ow, out_h: oh }
    }
    fn set_atlas_png(&mut self, bytes: &[u8], cols: u32, rows: u32) -> bool {
        match tiny_skia::Pixmap::decode_png(bytes) {
            Ok(pm) => { self.atlas = Some(Atlas { pixmap: pm, cols: cols.max(1), rows: rows.max(1) }); true }
            Err(_) => false,
        }
    }
    fn resize(&mut self, w: u32, h: u32) {
        self.out_w = w.max(1); self.out_h = h.max(1);
        self.pixmap = tiny_skia::Pixmap::new(self.out_w * self.ss, self.out_h * self.ss).unwrap();
        self.zbuf.clear();
        self.cmds.clear(); self.path_cache = None; self.path_dirty = true;
        self.clip = None; self.clip_stack.clear(); self.scratch = None;
    }
    fn composite_clip(&mut self) {
        let mask_opt = self.clip.take();
        if let Some(mask) = mask_opt {
            if let Some(ref sc) = self.scratch {
                let w = self.pixmap.width() as usize;
                let h = self.pixmap.height() as usize;
                let dst = self.pixmap.data_mut();
                let src = sc.data();
                let md = mask.data();
                let total = w * h;
                for idx in 0..total {
                    let cov = md[idx] as u32;
                    if cov == 0 { continue; }
                    let si = idx * 4;
                    if src[si] == 0 && src[si + 1] == 0 && src[si + 2] == 0 && src[si + 3] == 0 { continue; }
                    let sa = src[si + 3] as u32;
                    let k = (sa * cov) / 255;
                    let inv = 255 - k;
                    dst[si] = ((src[si] as u32 * cov + dst[si] as u32 * inv) / 255) as u8;
                    dst[si + 1] = ((src[si + 1] as u32 * cov + dst[si + 1] as u32 * inv) / 255) as u8;
                    dst[si + 2] = ((src[si + 2] as u32 * cov + dst[si + 2] as u32 * inv) / 255) as u8;
                    dst[si + 3] = ((sa * cov + dst[si + 3] as u32 * inv) / 255) as u8;
                }
            }
            self.clip = Some(mask);
        }
    }
    fn rasterize(&mut self, buf: &[f32]) {
        self.pixmap.fill(tiny_skia::Color::TRANSPARENT);
        self.cmds.clear();
        self.path_cache = None;
        self.path_dirty = true;
        self.clip = None;
        self.clip_stack.clear();
        let mut i = 0usize;
        let n = buf.len();
        let ssc = self.ss as f32;
        while i < n {
            let op = buf[i] as i32;
            i += 1;
            match op {
                1 => { if i + 2 > n { break; } self.cmds.push(Cmd::M(buf[i] * ssc, buf[i + 1] * ssc)); i += 2; self.path_dirty = true; }
                2 => { if i + 2 > n { break; } self.cmds.push(Cmd::L(buf[i] * ssc, buf[i + 1] * ssc)); i += 2; self.path_dirty = true; }
                3 => { if i + 4 > n { break; } self.cmds.push(Cmd::Q(buf[i] * ssc, buf[i + 1] * ssc, buf[i + 2] * ssc, buf[i + 3] * ssc)); i += 4; self.path_dirty = true; }
                4 => { if i + 6 > n { break; } self.cmds.push(Cmd::C(buf[i] * ssc, buf[i + 1] * ssc, buf[i + 2] * ssc, buf[i + 3] * ssc, buf[i + 4] * ssc, buf[i + 5] * ssc)); i += 6; self.path_dirty = true; }
                5 => { self.cmds.push(Cmd::Z); self.path_dirty = true; }
                6 => { self.cmds.clear(); self.path_dirty = true; }
                7 => {
                    if i + 5 > n { break; }
                    let r = buf[i].clamp(0.0, 255.0) as u8; let g = buf[i + 1].clamp(0.0, 255.0) as u8; let b = buf[i + 2].clamp(0.0, 255.0) as u8;
                    let a = buf[i + 3]; let rule = buf[i + 4] as i32;
                    i += 5;
                    if self.path_dirty { self.path_cache = build_path(&self.cmds); self.path_dirty = false; }
                    if let Some(ref path) = self.path_cache {
                        let mut paint = paint_rgba(r, g, b, a);
                        if self.ss > 1 { paint.anti_alias = false; }
                        let fr = if rule == 1 { tiny_skia::FillRule::EvenOdd } else { tiny_skia::FillRule::Winding };
                        if self.clip.is_some() {
                            let (w, h) = (self.pixmap.width(), self.pixmap.height());
                            let need = match self.scratch { Some(ref p) => p.width() != w || p.height() != h, None => true };
                            if need { self.scratch = tiny_skia::Pixmap::new(w, h); }
                            if let Some(ref mut sc) = self.scratch {
                                sc.fill(tiny_skia::Color::TRANSPARENT);
                                sc.fill_path(path, &paint, fr, tiny_skia::Transform::identity(), None);
                            }
                            self.composite_clip();
                        } else {
                            self.pixmap.fill_path(path, &paint, fr, tiny_skia::Transform::identity(), None);
                        }
                    }
                }
                8 => {
                    if i + 7 > n { break; }
                    let r = buf[i].clamp(0.0, 255.0) as u8; let g = buf[i + 1].clamp(0.0, 255.0) as u8; let b = buf[i + 2].clamp(0.0, 255.0) as u8;
                    let a = buf[i + 3]; let w = buf[i + 4] * ssc; let cap = buf[i + 5] as i32; let join = buf[i + 6] as i32;
                    i += 7;
                    if self.path_dirty { self.path_cache = build_path(&self.cmds); self.path_dirty = false; }
                    if let Some(ref path) = self.path_cache {
                        let mut paint = paint_rgba(r, g, b, a);
                        if self.ss > 1 { paint.anti_alias = false; }
                        let stroke = tiny_skia::Stroke {
                            width: w.max(0.01),
                            line_cap: match cap { 1 => tiny_skia::LineCap::Round, 2 => tiny_skia::LineCap::Square, _ => tiny_skia::LineCap::Butt },
                            line_join: match join { 1 => tiny_skia::LineJoin::Round, 2 => tiny_skia::LineJoin::Bevel, _ => tiny_skia::LineJoin::Miter },
                            miter_limit: 10.0, ..Default::default()
                        };
                        if self.clip.is_some() {
                            let (pw, ph) = (self.pixmap.width(), self.pixmap.height());
                            let need = match self.scratch { Some(ref p) => p.width() != pw || p.height() != ph, None => true };
                            if need { self.scratch = tiny_skia::Pixmap::new(pw, ph); }
                            if let Some(ref mut sc) = self.scratch {
                                sc.fill(tiny_skia::Color::TRANSPARENT);
                                sc.stroke_path(path, &paint, &stroke, tiny_skia::Transform::identity(), None);
                            }
                            self.composite_clip();
                        } else {
                            self.pixmap.stroke_path(path, &paint, &stroke, tiny_skia::Transform::identity(), None);
                        }
                    }
                }
                9 => {
                    if i + 1 > n { break; }
                    let rule = buf[i] as i32;
                    i += 1;
                    if self.path_dirty { self.path_cache = build_path(&self.cmds); self.path_dirty = false; }
                    if let Some(ref path) = self.path_cache {
                        let fr = if rule == 1 { tiny_skia::FillRule::EvenOdd } else { tiny_skia::FillRule::Winding };
                        if self.clip.is_some() {
                            let m = self.clip.as_mut().unwrap();
                            m.intersect_path(path, fr, true, tiny_skia::Transform::identity());
                        } else {
                            let (w, h) = (self.pixmap.width(), self.pixmap.height());
                            if let Some(mut m) = tiny_skia::Mask::new(w, h) {
                                m.fill_path(path, fr, true, tiny_skia::Transform::identity());
                                self.clip = Some(m);
                            }
                        }
                    }
                }
                10 => { self.clip_stack.push(self.clip.clone()); }
                11 => { self.clip = self.clip_stack.pop().unwrap_or(None); }
                12 => {
                    if i + 7 > n { break; }
                    let idx = buf[i] as i32; let cx = buf[i + 1]; let cy = buf[i + 2];
                    let dw = buf[i + 3]; let dh = buf[i + 4]; let al = buf[i + 5]; let rot = buf[i + 6];
                    i += 7;
                    if let Some(atlas) = self.atlas.take() {
                        draw_sprite_pm(&mut self.pixmap, &atlas.pixmap, idx, cx, cy, dw, dh, al, rot, atlas.cols, atlas.rows);
                        self.atlas = Some(atlas);
                    }
                }
                // 13=linear fill, 14=radial fill, 15=linear stroke, 16=radial stroke
                13 | 14 | 15 | 16 => {
                    let is_stroke = op == 15 || op == 16;
                    let is_radial = op == 14 || op == 16;
                    let coord_n = if is_radial { 6 } else { 4 };
                    if i + coord_n + 1 > n { break; }
                    let (mut x0, mut y0, mut r0, mut x1, mut y1, mut r1) = (0.0f32, 0.0f32, 0.0f32, 0.0f32, 0.0f32, 0.0f32);
                    if is_radial {
                        x0 = buf[i]; y0 = buf[i + 1]; r0 = buf[i + 2];
                        x1 = buf[i + 3]; y1 = buf[i + 4]; r1 = buf[i + 5];
                    } else {
                        x0 = buf[i]; y0 = buf[i + 1]; x1 = buf[i + 2]; y1 = buf[i + 3];
                    }
                    i += coord_n;
                    let ns = buf[i].max(0.0) as usize; i += 1;
                    if i + ns * 5 + if is_stroke { 3 } else { 1 } > n { break; }
                    let mut stops: Vec<tiny_skia::GradientStop> = Vec::with_capacity(ns);
                    for _ in 0..ns {
                        let pos = buf[i].clamp(0.0, 1.0);
                        let r = buf[i + 1].clamp(0.0, 255.0) as u8;
                        let g = buf[i + 2].clamp(0.0, 255.0) as u8;
                        let b = buf[i + 3].clamp(0.0, 255.0) as u8;
                        let a = (buf[i + 4].clamp(0.0, 1.0) * 255.0).round() as u8;
                        stops.push(tiny_skia::GradientStop::new(pos, tiny_skia::Color::from_rgba8(r, g, b, a)));
                        i += 5;
                    }
                    let fr_rule = if is_stroke { 0 } else { let rv = buf[i] as i32; i += 1; rv };
                    let (sw, cap, join) = if is_stroke {
                        let w = buf[i]; let c = buf[i + 1] as i32; let j = buf[i + 2] as i32; i += 3;
                        (w.max(0.01), c, j)
                    } else { (0.0f32, 0, 0) };
                    let shader = if is_radial {
                        tiny_skia::RadialGradient::new(
                            tiny_skia::Point { x: x0, y: y0 }, r0.max(0.0),
                            tiny_skia::Point { x: x1, y: y1 }, r1.max(0.0),
                            stops, tiny_skia::SpreadMode::Pad, tiny_skia::Transform::identity(),
                        )
                    } else {
                        tiny_skia::LinearGradient::new(
                            tiny_skia::Point { x: x0, y: y0 }, tiny_skia::Point { x: x1, y: y1 },
                            stops, tiny_skia::SpreadMode::Pad, tiny_skia::Transform::identity(),
                        )
                    };
                    if let Some(sh) = shader {
                        let mut paint = tiny_skia::Paint::default();
                        paint.shader = sh;
                        paint.anti_alias = true;
                        if self.path_dirty { self.path_cache = build_path(&self.cmds); self.path_dirty = false; }
                        if let Some(ref path) = self.path_cache {
                            if is_stroke {
                                let stroke = tiny_skia::Stroke {
                                    width: sw,
                                    line_cap: match cap { 1 => tiny_skia::LineCap::Round, 2 => tiny_skia::LineCap::Square, _ => tiny_skia::LineCap::Butt },
                                    line_join: match join { 1 => tiny_skia::LineJoin::Round, 2 => tiny_skia::LineJoin::Bevel, _ => tiny_skia::LineJoin::Miter },
                                    miter_limit: 10.0, ..Default::default()
                                };
                                if self.clip.is_some() {
                                    let (pw, ph) = (self.pixmap.width(), self.pixmap.height());
                                    let need = match self.scratch { Some(ref p) => p.width() != pw || p.height() != ph, None => true };
                                    if need { self.scratch = tiny_skia::Pixmap::new(pw, ph); }
                                    if let Some(ref mut sc) = self.scratch {
                                        sc.fill(tiny_skia::Color::TRANSPARENT);
                                        sc.stroke_path(path, &paint, &stroke, tiny_skia::Transform::identity(), None);
                                    }
                                    self.composite_clip();
                                } else {
                                    self.pixmap.stroke_path(path, &paint, &stroke, tiny_skia::Transform::identity(), None);
                                }
                            } else {
                                let fr = if fr_rule == 1 { tiny_skia::FillRule::EvenOdd } else { tiny_skia::FillRule::Winding };
                                if self.clip.is_some() {
                                    let (w, h) = (self.pixmap.width(), self.pixmap.height());
                                    let need = match self.scratch { Some(ref p) => p.width() != w || p.height() != h, None => true };
                                    if need { self.scratch = tiny_skia::Pixmap::new(w, h); }
                                    if let Some(ref mut sc) = self.scratch {
                                        sc.fill(tiny_skia::Color::TRANSPARENT);
                                        sc.fill_path(path, &paint, fr, tiny_skia::Transform::identity(), None);
                                    }
                                    self.composite_clip();
                                } else {
                                    self.pixmap.fill_path(path, &paint, fr, tiny_skia::Transform::identity(), None);
                                }
                            }
                        }
                    }
                }
                // 17=warped sprite (idx,cx,cy,w,h,alpha,rot,flap,sweep,wingOpen,sway,swayPhase,skirt,skirtPhase,bend)
                17 => {
                    if i + 15 > n { break; }
                    let idx = buf[i] as i32; let cx = buf[i + 1]; let cy = buf[i + 2];
                    let dw = buf[i + 3]; let dh = buf[i + 4]; let al = buf[i + 5]; let rot = buf[i + 6];
                    let flap = buf[i + 7]; let sweep = buf[i + 8]; let wing_open = buf[i + 9];
                    let sway = buf[i + 10]; let sway_phase = buf[i + 11];
                    let skirt = buf[i + 12]; let skirt_phase = buf[i + 13]; let bend = buf[i + 14];
                    i += 15;
                    if let Some(atlas) = self.atlas.take() {
                        draw_warp_pm(&mut self.pixmap, &atlas.pixmap, idx, cx, cy, dw, dh, al, rot, atlas.cols, atlas.rows, flap, sweep, wing_open, sway, sway_phase, skirt, skirt_phase, bend);
                        self.atlas = Some(atlas);
                    }
                }
                // 18=warped sprite + limb parts (idx,cx,cy,w,h,alpha,rot,flap,sweep,wingOpen,sway,swayPhase,skirt,skirtPhase,bend,np, 7*np: pu,pv,ru,rv,ang,du,dv)
                18 => {
                    if i + 16 > n { break; }
                    let idx = buf[i] as i32; let cx = buf[i + 1]; let cy = buf[i + 2];
                    let dw = buf[i + 3]; let dh = buf[i + 4]; let al = buf[i + 5]; let rot = buf[i + 6];
                    let flap = buf[i + 7]; let sweep = buf[i + 8]; let wing_open = buf[i + 9];
                    let sway = buf[i + 10]; let sway_phase = buf[i + 11];
                    let skirt = buf[i + 12]; let skirt_phase = buf[i + 13]; let bend = buf[i + 14];
                    let np = buf[i + 15] as i32;
                    if np < 0 || np > 4 || i + 16 + (np as usize) * 9 > n { break; }
                    let plen = np as usize * 9;
                    let mut parts = [0f32; 36];
                    for k in 0..plen { parts[k] = buf[i + 16 + k]; }
                    i += 16 + plen;
                    if let Some(atlas) = self.atlas.take() {
                        draw_limb_pm(&mut self.pixmap, &atlas.pixmap, idx, cx, cy, dw, dh, al, rot, atlas.cols, atlas.rows, flap, sweep, wing_open, sway, sway_phase, skirt, skirt_phase, bend, &parts[..plen]);
                        self.atlas = Some(atlas);
                    }
                }
                // 20=3D mesh: ntri, flags(bit0 clearZ, bit1 writeZ), per tri 3 verts * [x,y,z,r,g,b,a]
                20 => {
                    if i + 2 > n { break; }
                    let ntri = buf[i] as i32; let flags = buf[i + 1] as i32;
                    if ntri < 0 { break; }
                    let need = (ntri as usize) * 21;
                    if i + 2 + need > n { break; }
                    let base_i = i + 2;
                    let (w, h) = (self.pixmap.width() as i32, self.pixmap.height() as i32);
                    let total = (w * h) as usize;
                    if self.zbuf.len() != total {
                        self.zbuf.clear(); self.zbuf.resize(total, f32::NEG_INFINITY);
                    }
                    if (flags & 1) != 0 { self.zbuf.fill(f32::NEG_INFINITY); }
                    let write_z = (flags & 2) != 0;
                    let pix = self.pixmap.data_mut();
                    let zb = &mut self.zbuf;
                    let inv255 = 1.0f32 / 255.0;
                    for t in 0..(ntri as usize) {
                        let b = base_i + t * 21;
                        let x0 = buf[b]; let y0 = buf[b + 1]; let z0 = buf[b + 2];
                        let r0 = buf[b + 3]; let g0 = buf[b + 4]; let b0 = buf[b + 5]; let a0 = buf[b + 6];
                        let x1 = buf[b + 7]; let y1 = buf[b + 8]; let z1 = buf[b + 9];
                        let r1 = buf[b + 10]; let g1 = buf[b + 11]; let b1 = buf[b + 12]; let a1 = buf[b + 13];
                        let x2 = buf[b + 14]; let y2 = buf[b + 15]; let z2 = buf[b + 16];
                        let r2 = buf[b + 17]; let g2 = buf[b + 18]; let b2 = buf[b + 19]; let a2 = buf[b + 20];
                        let minx = x0.min(x1).min(x2).floor().max(0.0) as i32;
                        let maxx = x0.max(x1).max(x2).ceil().min((w - 1) as f32) as i32;
                        let miny = y0.min(y1).min(y2).floor().max(0.0) as i32;
                        let maxy = y0.max(y1).max(y2).ceil().min((h - 1) as f32) as i32;
                        if minx > maxx || miny > maxy { continue; }
                        let area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0);
                        if area.abs() < 1e-6 { continue; }
                        let inv = 1.0 / area;
                        // edge functions w0, w1 with linear pixel/row steps
                        let e0_dx = (y1 - y2) * inv; let e0_dy = (x2 - x1) * inv;
                        let e1_dx = (y2 - y0) * inv; let e1_dy = (x0 - x2) * inv;
                        let fx0 = minx as f32 + 0.5; let fy0 = miny as f32 + 0.5;
                        let rw0 = ((x1 - fx0) * (y2 - fy0) - (x2 - fx0) * (y1 - fy0)) * inv;
                        let rw1 = ((x2 - fx0) * (y0 - fy0) - (x0 - fx0) * (y2 - fy0)) * inv;
                        // attribute gradients (a = a2 + w0*(a0-a2) + w1*(a1-a2))
                        let dz0 = z0 - z2; let dz1 = z1 - z2; let dzdx = e0_dx * dz0 + e1_dx * dz1; let dzdy = e0_dy * dz0 + e1_dy * dz1;
                        let dr0 = r0 - r2; let dr1 = r1 - r2; let drdx = e0_dx * dr0 + e1_dx * dr1; let drdy = e0_dy * dr0 + e1_dy * dr1;
                        let dg0 = g0 - g2; let dg1 = g1 - g2; let dgdx = e0_dx * dg0 + e1_dx * dg1; let dgdy = e0_dy * dg0 + e1_dy * dg1;
                        let db0 = b0 - b2; let db1 = b1 - b2; let dbdx = e0_dx * db0 + e1_dx * db1; let dbdy = e0_dy * db0 + e1_dy * db1;
                        let da0 = a0 - a2; let da1 = a1 - a2; let dadx = e0_dx * da0 + e1_dx * da1; let dady = e0_dy * da0 + e1_dy * da1;
                        let mut row_w0 = rw0; let mut row_w1 = rw1;
                        let mut row_z = z2 + rw0 * dz0 + rw1 * dz1;
                        let mut row_r = r2 + rw0 * dr0 + rw1 * dr1;
                        let mut row_g = g2 + rw0 * dg0 + rw1 * dg1;
                        let mut row_b = b2 + rw0 * db0 + rw1 * db1;
                        let mut row_a = a2 + rw0 * da0 + rw1 * da1;
                        for py in miny..=maxy {
                            let mut w0 = row_w0; let mut w1 = row_w1;
                            let mut z = row_z; let mut r = row_r; let mut g = row_g; let mut bl = row_b; let mut a = row_a;
                            let row_di = (py * w) as usize + minx as usize;
                            for px in minx..=maxx {
                                if w0 >= -0.0005 && w1 >= -0.0005 && w0 + w1 <= 1.0005 {
                                    let di = row_di + (px - minx) as usize;
                                    if z > zb[di] {
                                        let sa = (a * inv255).clamp(0.0, 1.0);
                                        if sa > 0.0019 {
                                            if sa >= 0.998 || write_z { zb[di] = z; }
                                            let o = di * 4;
                                            if sa >= 0.998 {
                                                pix[o] = (r * sa).min(255.0) as u8;
                                                pix[o + 1] = (g * sa).min(255.0) as u8;
                                                pix[o + 2] = (bl * sa).min(255.0) as u8;
                                                pix[o + 3] = (a * sa).min(255.0) as u8;
                                            } else {
                                                let inv_a = 1.0 - sa;
                                                pix[o] = (r * sa + pix[o] as f32 * inv_a).min(255.0) as u8;
                                                pix[o + 1] = (g * sa + pix[o + 1] as f32 * inv_a).min(255.0) as u8;
                                                pix[o + 2] = (bl * sa + pix[o + 2] as f32 * inv_a).min(255.0) as u8;
                                                pix[o + 3] = (a * sa + pix[o + 3] as f32 * inv_a).min(255.0) as u8;
                                            }
                                        }
                                    }
                                }
                                w0 += e0_dx; w1 += e1_dx; z += dzdx; r += drdx; g += dgdx; bl += dbdx; a += dadx;
                            }
                            row_w0 += e0_dy; row_w1 += e1_dy;
                            row_z += dzdy; row_r += drdy; row_g += dgdy; row_b += dbdy; row_a += dady;
                        }
                    }
                    i += 2 + need;
                }
                // 21=3D textured mesh: ntri, flags(bit0 clearZ, bit1 writeZ), per tri 3 verts * [x,y,z,u,v,r,g,b,a]
                // Texture = current atlas pixmap (whole image, UV 0..1); texture is premultiplied RGBA.
                21 => {
                    if i + 2 > n { break; }
                    let ntri = buf[i] as i32; let flags = buf[i + 1] as i32;
                    if ntri < 0 { break; }
                    let need = (ntri as usize) * 30;
                    if i + 2 + need > n { break; }
                    let base_i = i + 2;
                    let (w, h) = (self.pixmap.width() as i32, self.pixmap.height() as i32);
                    let total = (w * h) as usize;
                    if self.zbuf.len() != total { self.zbuf.clear(); self.zbuf.resize(total, f32::NEG_INFINITY); }
                    if (flags & 1) != 0 { self.zbuf.fill(f32::NEG_INFINITY); }
                    let write_z = (flags & 2) != 0;
                    if let Some(atlas) = self.atlas.take() {
                        let (_tw, _th) = (atlas.pixmap.width() as usize, atlas.pixmap.height() as usize);
                        let tex = atlas.pixmap.data();
                        let twf = _tw as f32; let thf = _th as f32;
                        let max_fx = (_tw as f32 - 2.0).max(0.0); let max_fy = (_th as f32 - 2.0).max(0.0);
                        let stride = _tw * 4;
                        let pix = self.pixmap.data_mut();
                        let zb = &mut self.zbuf;
                        let inv255 = 1.0f32 / 255.0;
                        if _tw >= 2 && _th >= 2 {
                            for t in 0..(ntri as usize) {
                                let b = base_i + t * 30;
                                let x0 = buf[b]; let y0 = buf[b + 1]; let z0 = buf[b + 2];
                                let u0 = buf[b + 3]; let v0 = buf[b + 4];
                                let r0 = buf[b + 5]; let g0 = buf[b + 6]; let b0 = buf[b + 7]; let a0 = buf[b + 8];
                                let x1 = buf[b + 10]; let y1 = buf[b + 11]; let z1 = buf[b + 12];
                                let u1 = buf[b + 13]; let v1 = buf[b + 14];
                                let r1 = buf[b + 15]; let g1 = buf[b + 16]; let b1 = buf[b + 17]; let a1 = buf[b + 18];
                                let x2 = buf[b + 20]; let y2 = buf[b + 21]; let z2 = buf[b + 22];
                                let u2 = buf[b + 23]; let v2 = buf[b + 24];
                                let r2 = buf[b + 25]; let g2 = buf[b + 26]; let b2 = buf[b + 27]; let a2 = buf[b + 28];
                                let minx = x0.min(x1).min(x2).floor().max(0.0) as i32;
                                let maxx = x0.max(x1).max(x2).ceil().min((w - 1) as f32) as i32;
                                let miny = y0.min(y1).min(y2).floor().max(0.0) as i32;
                                let maxy = y0.max(y1).max(y2).ceil().min((h - 1) as f32) as i32;
                                if minx > maxx || miny > maxy { continue; }
                                let area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0);
                                if area.abs() < 1e-6 { continue; }
                                let inv = 1.0 / area;
                                let e0_dx = (y1 - y2) * inv; let e0_dy = (x2 - x1) * inv;
                                let e1_dx = (y2 - y0) * inv; let e1_dy = (x0 - x2) * inv;
                                let fx0 = minx as f32 + 0.5; let fy0 = miny as f32 + 0.5;
                                let rw0 = ((x1 - fx0) * (y2 - fy0) - (x2 - fx0) * (y1 - fy0)) * inv;
                                let rw1 = ((x2 - fx0) * (y0 - fy0) - (x0 - fx0) * (y2 - fy0)) * inv;
                                let dz0 = z0 - z2; let dz1 = z1 - z2; let dzdx = e0_dx * dz0 + e1_dx * dz1; let dzdy = e0_dy * dz0 + e1_dy * dz1;
                                let du0 = u0 - u2; let du1 = u1 - u2; let dudx = e0_dx * du0 + e1_dx * du1; let dudy = e0_dy * du0 + e1_dy * du1;
                                let dv0 = v0 - v2; let dv1 = v1 - v2; let dvdx = e0_dx * dv0 + e1_dx * dv1; let dvdy = e0_dy * dv0 + e1_dy * dv1;
                                let dr0 = r0 - r2; let dr1 = r1 - r2; let drdx = e0_dx * dr0 + e1_dx * dr1; let drdy = e0_dy * dr0 + e1_dy * dr1;
                                let dg0 = g0 - g2; let dg1 = g1 - g2; let dgdx = e0_dx * dg0 + e1_dx * dg1; let dgdy = e0_dy * dg0 + e1_dy * dg1;
                                let db0 = b0 - b2; let db1 = b1 - b2; let dbdx = e0_dx * db0 + e1_dx * db1; let dbdy = e0_dy * db0 + e1_dy * db1;
                                let da0 = a0 - a2; let da1 = a1 - a2; let dadx = e0_dx * da0 + e1_dx * da1; let dady = e0_dy * da0 + e1_dy * da1;
                                let mut row_w0 = rw0; let mut row_w1 = rw1;
                                let mut row_z = z2 + rw0 * dz0 + rw1 * dz1;
                                let mut row_u = u2 + rw0 * du0 + rw1 * du1;
                                let mut row_v = v2 + rw0 * dv0 + rw1 * dv1;
                                let mut row_r = r2 + rw0 * dr0 + rw1 * dr1;
                                let mut row_g = g2 + rw0 * dg0 + rw1 * dg1;
                                let mut row_b = b2 + rw0 * db0 + rw1 * db1;
                                let mut row_a = a2 + rw0 * da0 + rw1 * da1;
                                for py in miny..=maxy {
                                    let mut w0 = row_w0; let mut w1 = row_w1;
                                    let mut z = row_z; let mut u = row_u; let mut v = row_v;
                                    let mut r = row_r; let mut g = row_g; let mut bl = row_b; let mut a = row_a;
                                    let row_di = (py * w) as usize + minx as usize;
                                    for px in minx..=maxx {
                                        if w0 >= -0.0005 && w1 >= -0.0005 && w0 + w1 <= 1.0005 {
                                            let di = row_di + (px - minx) as usize;
                                            if z > zb[di] {
                                                let uuc = (u.clamp(0.0, 1.0) * twf - 0.5).clamp(0.0, max_fx);
                                                let vvc = (v.clamp(0.0, 1.0) * thf - 0.5).clamp(0.0, max_fy);
                                                let tx = uuc as usize; let ty = vvc as usize;
                                                let fx2 = uuc - tx as f32; let fy2 = vvc - ty as f32;
                                                let off = ty * stride + tx * 4;
                                                let o00 = off; let o10 = off + 4; let o01 = off + stride; let o11 = off + stride + 4;
                                                let a00 = tex[o00 + 3] as f32; let a10 = tex[o10 + 3] as f32; let a01 = tex[o01 + 3] as f32; let a11 = tex[o11 + 3] as f32;
                                                let top_a = a00 + (a10 - a00) * fx2; let bot_a = a01 + (a11 - a01) * fx2;
                                                let ta = top_a + (bot_a - top_a) * fy2;
                                                if ta > 0.5 {
                                                    let va = a * inv255;
                                                    let out_a = ta * va;
                                                    if out_a > 0.5 {
                                                        if va >= 0.998 || write_z { zb[di] = z; }
                                                        let r00 = tex[o00] as f32; let r10 = tex[o10] as f32; let r01 = tex[o01] as f32; let r11 = tex[o11] as f32;
                                                        let top_r = r00 + (r10 - r00) * fx2; let bot_r = r01 + (r11 - r01) * fx2; let tr = top_r + (bot_r - top_r) * fy2;
                                                        let g00 = tex[o00 + 1] as f32; let g10 = tex[o10 + 1] as f32; let g01 = tex[o01 + 1] as f32; let g11 = tex[o11 + 1] as f32;
                                                        let top_g = g00 + (g10 - g00) * fx2; let bot_g = g01 + (g11 - g01) * fx2; let tg = top_g + (bot_g - top_g) * fy2;
                                                        let b00 = tex[o00 + 2] as f32; let b10 = tex[o10 + 2] as f32; let b01 = tex[o01 + 2] as f32; let b11 = tex[o11 + 2] as f32;
                                                        let top_b = b00 + (b10 - b00) * fx2; let bot_b = b01 + (b11 - b01) * fx2; let tb = top_b + (bot_b - top_b) * fy2;
                                                        let vr = r * inv255; let vg = g * inv255; let vb = bl * inv255;
                                                        let sa = out_a * inv255;
                                                        let o = di * 4;
                                                        if sa >= 0.998 {
                                                            pix[o] = (tr * vr * va).min(255.0) as u8;
                                                            pix[o + 1] = (tg * vg * va).min(255.0) as u8;
                                                            pix[o + 2] = (tb * vb * va).min(255.0) as u8;
                                                            pix[o + 3] = out_a.min(255.0) as u8;
                                                        } else {
                                                            let inv_a = 1.0 - sa;
                                                            pix[o] = (tr * vr * va + pix[o] as f32 * inv_a).min(255.0) as u8;
                                                            pix[o + 1] = (tg * vg * va + pix[o + 1] as f32 * inv_a).min(255.0) as u8;
                                                            pix[o + 2] = (tb * vb * va + pix[o + 2] as f32 * inv_a).min(255.0) as u8;
                                                            pix[o + 3] = (out_a + pix[o + 3] as f32 * inv_a).min(255.0) as u8;
                                                        }
                                                    }
                                                }
                                            }
                                        }
                                        w0 += e0_dx; w1 += e1_dx; z += dzdx; u += dudx; v += dvdx;
                                        r += drdx; g += dgdx; bl += dbdx; a += dadx;
                                    }
                                    row_w0 += e0_dy; row_w1 += e1_dy;
                                    row_z += dzdy; row_u += dudy; row_v += dvdy;
                                    row_r += drdy; row_g += dgdy; row_b += dbdy; row_a += dady;
                                }
                            }
                        }
                        self.atlas = Some(atlas);
                    }
                    i += 2 + need;
                }
                _ => { break; }
            }
        }
    }
    // Convert premultiplied RGBA pixmap into premultiplied BGRA buffer (for DIB); box-filter when supersampled.
    fn to_bgra(&mut self) -> &mut [u8] {
        let ss = self.ss as usize;
        let ow = self.out_w as usize; let oh = self.out_h as usize;
        let out_len = ow * oh * 4;
        if self.bgra.len() != out_len { self.bgra.resize(out_len, 0); }
        let src = self.pixmap.data();
        if ss <= 1 {
            let n = out_len.min(src.len());
            let mut i = 0;
            while i < n {
                self.bgra[i] = src[i + 2];
                self.bgra[i + 1] = src[i + 1];
                self.bgra[i + 2] = src[i];
                self.bgra[i + 3] = src[i + 3];
                i += 4;
            }
            return &mut self.bgra;
        }
        let sw = self.pixmap.width() as usize;
        let den = (ss * ss) as u32;
        let half = den / 2;
        for oy in 0..oh {
            for ox in 0..ow {
                let mut r = 0u32; let mut g = 0u32; let mut b = 0u32; let mut a = 0u32;
                for dy in 0..ss {
                    let row = (oy * ss + dy) * sw;
                    for dx in 0..ss {
                        let si = (row + ox * ss + dx) * 4;
                        r += src[si] as u32; g += src[si + 1] as u32; b += src[si + 2] as u32; a += src[si + 3] as u32;
                    }
                }
                let o = (oy * ow + ox) * 4;
                self.bgra[o] = ((b + half) / den) as u8;
                self.bgra[o + 1] = ((g + half) / den) as u8;
                self.bgra[o + 2] = ((r + half) / den) as u8;
                self.bgra[o + 3] = ((a + half) / den) as u8;
            }
        }
        &mut self.bgra
    }
}

fn parse_hex(s: &str) -> Option<[u8; 3]> {
    let t = s.trim().trim_start_matches('#');
    if t.len() != 6 { return None; }
    let r = u8::from_str_radix(&t[0..2], 16).ok()?;
    let g = u8::from_str_radix(&t[2..4], 16).ok()?;
    let b = u8::from_str_radix(&t[4..6], 16).ok()?;
    Some([r, g, b])
}

fn json_str_field(json: &str, key: &str) -> Option<String> {
    let pat = format!("\"{}\"", key);
    let p = json.find(&pat)?;
    let rest = &json[p + pat.len()..];
    let colon = rest.find(':')?;
    let after = rest[colon + 1..].trim_start();
    if !after.starts_with('"') { return None; }
    let s = &after[1..];
    let end = s.find('"')?;
    Some(s[..end].to_string())
}

fn json_num_field(json: &str, key: &str) -> Option<f64> {
    let pat = format!("\"{}\"", key);
    let p = json.find(&pat)?;
    let rest = &json[p + pat.len()..];
    let colon = rest.find(':')?;
    let after = rest[colon + 1..].trim_start();
    let end = after.find(|c: char| !(c.is_ascii_digit() || c == '.' || c == '-' || c == '+')).unwrap_or(after.len());
    after[..end].parse().ok()
}

fn sample_bg(cx: i32, cy: i32) -> Option<(u8, u8, u8)> {
    unsafe {
        let hdc = GetDC(ptr::null_mut());
        if hdc.is_null() { return None; }
        let mut r = 0u64; let mut g = 0u64; let mut b = 0u64; let mut n = 0u64;
        let rad = 15.0f32;
        for k in 0..12 {
            let a = k as f32 * (std::f32::consts::TAU / 12.0) + 0.26;
            let x = cx + (rad * a.cos()).round() as i32;
            let y = cy + (rad * a.sin()).round() as i32;
            let c = GetPixel(hdc, x, y);
            if c != 0xFFFFFFFF {
                b += (c & 0xFF) as u64; g += ((c >> 8) & 0xFF) as u64; r += ((c >> 16) & 0xFF) as u64; n += 1;
            }
        }
        ReleaseDC(ptr::null_mut(), hdc);
        if n == 0 { None } else { Some(((r / n) as u8, (g / n) as u8, (b / n) as u8)) }
    }
}

// Windows-style adaptive contrast: dark bg -> white, light bg -> black ring + white core,
// colored bg -> inverted color (+ black/white outline for edge contrast).
fn contrast_pair(bg: (u8, u8, u8)) -> ([u8; 3], [u8; 3]) {
    let (r, g, b) = (bg.0 as f32, bg.1 as f32, bg.2 as f32);
    let mx = r.max(g).max(b); let mn = r.min(g).min(b);
    let luma = 0.299 * r + 0.587 * g + 0.114 * b;
    let sat = mx - mn;
    if luma < 90.0 && sat < 70.0 {
        ([255, 255, 255], [255, 255, 255])
    } else if luma > 170.0 && sat < 70.0 {
        ([0, 0, 0], [255, 255, 255])
    } else {
        let inv = [(255.0 - r) as u8, (255.0 - g) as u8, (255.0 - b) as u8];
        let fl = 0.299 * inv[0] as f32 + 0.587 * inv[1] as f32 + 0.114 * inv[2] as f32;
        let ol = if fl > 128.0 { [0, 0, 0] } else { [255, 255, 255] };
        (ol, inv)
    }
}

fn draw_hint_ring_sk(pm: &mut tiny_skia::Pixmap, cx: f32, cy: f32, outline: [u8; 3], dpi: f32) {
    let w = pm.width() as f32; let h = pm.height() as f32;
    if cx < -24.0 || cy < -24.0 || cx > w + 24.0 || cy > h + 24.0 { return; }
    let tr = tiny_skia::Transform::identity();
    let r = 6.4 * dpi;
    // faint soft halo so the thin ring stays visible on dark desktops; the interior is fully transparent
    if let Some(halo) = tiny_skia::PathBuilder::from_circle(cx, cy, r) {
        let hp = paint_rgba(outline[0], outline[1], outline[2], 0.12);
        let hs = tiny_skia::Stroke { width: 3.4 * dpi, ..Default::default() };
        pm.stroke_path(&halo, &hp, &hs, tr, None);
    }
    if let Some(ring) = tiny_skia::PathBuilder::from_circle(cx, cy, r) {
        let op = paint_rgba(outline[0], outline[1], outline[2], 0.96);
        let os = tiny_skia::Stroke { width: 1.45 * dpi, ..Default::default() };
        pm.stroke_path(&ring, &op, &os, tr, None);
    }
}

// Clean four-point star hotspot; charge (long press) brightens/enlarges it, release emits a restrained ring pulse.
fn draw_hint_star_sk(pm: &mut tiny_skia::Pixmap, cx: f32, cy: f32, outline: [u8; 3], fill: [u8; 3], charge: f32, pulse: f32, dpi: f32) {
    let w = pm.width() as f32; let h = pm.height() as f32;
    if cx < -44.0 || cy < -44.0 || cx > w + 44.0 || cy > h + 44.0 { return; }
    let tr = tiny_skia::Transform::identity();
    let ch = charge.clamp(0.0, 1.0);
    let k = 1.0 + 0.38 * ch;
    let ro = 10.5 * dpi * k;
    let ri = 2.7 * dpi * (1.0 + 0.28 * ch);
    // soft halo behind the star: stacked translucent circles fake a smooth radial falloff
    let glow_r = ro * (1.5 + 0.55 * ch);
    let steps = 9;
    for i in 0..steps {
        let t = i as f32 / (steps - 1) as f32; // 0 outer -> 1 inner
        let rad = glow_r * (1.85 - 1.15 * t);
        let a = (0.018 + 0.055 * t) * (1.0 + 1.1 * ch);
        if let Some(g) = tiny_skia::PathBuilder::from_circle(cx, cy, rad) {
            let p = paint_rgba(fill[0], fill[1], fill[2], a);
            pm.fill_path(&g, &p, tiny_skia::FillRule::Winding, tr, None);
        }
    }
    // four-point star path
    let mut pb = tiny_skia::PathBuilder::new();
    for i in 0..8 {
        let ang = -std::f32::consts::FRAC_PI_2 + i as f32 * std::f32::consts::PI / 4.0;
        let rad = if i % 2 == 0 { ro } else { ri };
        let px = cx + ang.cos() * rad; let py = cy + ang.sin() * rad;
        if i == 0 { pb.move_to(px, py); } else { pb.line_to(px, py); }
    }
    pb.close();
    if let Some(star) = pb.finish() {
        // charge lifts fill toward pure white for a "charging" brightness
        let mix = |c: u8| -> u8 { (c as f32 + (255.0 - c as f32) * 0.55 * ch) as u8 };
        let fp = paint_rgba(mix(fill[0]), mix(fill[1]), mix(fill[2]), 0.95 + 0.05 * ch);
        pm.fill_path(&star, &fp, tiny_skia::FillRule::Winding, tr, None);
        let op = paint_rgba(outline[0], outline[1], outline[2], 0.96);
        let os = tiny_skia::Stroke { width: (1.7 + 0.5 * ch) * dpi, line_join: tiny_skia::LineJoin::Round, ..Default::default() };
        pm.stroke_path(&star, &op, &os, tr, None);
    }
    // tiny bright core dot for readability
    if let Some(core) = tiny_skia::PathBuilder::from_circle(cx, cy, (1.25 + 0.5 * ch) * dpi) {
        let cp = paint_rgba(255, 255, 255, 0.92);
        pm.fill_path(&core, &cp, tiny_skia::FillRule::Winding, tr, None);
    }
    // release pulse: one clean expanding thin ring
    if pulse >= 0.0 && pulse < 1.0 {
        let pr = ro * (1.15 + 1.55 * pulse);
        let pa = (1.0 - pulse) * 0.55;
        if let Some(ring) = tiny_skia::PathBuilder::from_circle(cx, cy, pr) {
            let p = paint_rgba(outline[0], outline[1], outline[2], pa);
            let st = tiny_skia::Stroke { width: 1.5 * dpi * (1.0 - 0.4 * pulse), ..Default::default() };
            pm.stroke_path(&ring, &p, &st, tr, None);
        }
    }
}

// ================= DIB + overlay =================
struct Dib { mem_dc: HDC, hbmp: HANDLE, bits: *mut u8, w: i32, h: i32 }
impl Dib {
    fn new(w: i32, h: i32) -> Option<Dib> {
        unsafe {
            let screen_dc = GetDC(ptr::null_mut());
            let mem_dc = CreateCompatibleDC(screen_dc);
            let bi = BITMAPINFO {
                bmiHeader: BITMAPINFOHEADER {
                    biSize: 40, biWidth: w, biHeight: -h, biPlanes: 1, biBitCount: 32,
                    biCompression: 0, biSizeImage: 0, biXPelsPerMeter: 0, biYPelsPerMeter: 0, biClrUsed: 0, biClrImportant: 0,
                },
                bmiColors: [0],
            };
            let mut bits: *mut c_void = ptr::null_mut();
            let hbmp = CreateDIBSection(screen_dc, &bi, 0, &mut bits, ptr::null_mut(), 0);
            ReleaseDC(ptr::null_mut(), screen_dc);
            if hbmp.is_null() || mem_dc.is_null() { return None; }
            SelectObject(mem_dc, hbmp);
            Some(Dib { mem_dc, hbmp, bits: bits as *mut u8, w, h })
        }
    }
    fn free(&self) {
        unsafe { if !self.hbmp.is_null() { DeleteObject(self.hbmp); } if !self.mem_dc.is_null() { DeleteDC(self.mem_dc); } }
    }
}

#[repr(C)]
struct Pmc {
    cb: u32, page_fault_count: u32, peak_working_set_size: usize, working_set_size: usize,
    quota_peak_paged_pool_usage: usize, quota_paged_pool_usage: usize,
    quota_peak_non_paged_pool_usage: usize, quota_non_paged_pool_usage: usize,
    pagefile_usage: usize, peak_pagefile_usage: usize, private_usage: usize,
}
fn mem_info() -> (f64, f64) {
    let mut p = Pmc { cb: std::mem::size_of::<Pmc>() as u32, page_fault_count: 0, peak_working_set_size: 0, working_set_size: 0, quota_peak_paged_pool_usage: 0, quota_paged_pool_usage: 0, quota_peak_non_paged_pool_usage: 0, quota_non_paged_pool_usage: 0, pagefile_usage: 0, peak_pagefile_usage: 0, private_usage: 0 };
    unsafe { K32GetProcessMemoryInfo(GetCurrentProcess(), &mut p, std::mem::size_of::<Pmc>() as u32); }
    (p.working_set_size as f64 / 1048576.0, p.private_usage as f64 / 1048576.0)
}

// ================= Settings =================
fn norm_toy(raw: &str) -> String {
    let mut has_yarn = false; let mut has_paper = false; let mut has_bird = false; let mut has_bfly = false;
    for part in raw.split(|c: char| c == ',' || c == ';' || c == '|' || c.is_whitespace()) {
        match part.trim().to_lowercase().as_str() {
            "yarn" => has_yarn = true,
            "paper" => has_paper = true,
            "bird" | "mouse" => has_bird = true,
            "butterfly" | "bfly" => has_bfly = true,
            _ => {}
        }
    }
    let mut v = Vec::new();
    if has_yarn { v.push("yarn"); }
    if has_paper { v.push("paper"); }
    if has_bird { v.push("bird"); }
    if has_bfly { v.push("butterfly"); }
    if v.is_empty() { "none".to_string() } else { v.join(",") }
}

#[derive(Clone)]
struct Settings { mode: String, scale_pct: i32, hint: String, toy: String, hint_color: String, hint_outline: String, hint_fill: String, trail: String, hint_shape: String, coat: String }
impl Default for Settings {
    fn default() -> Self { Settings { mode: "replace".to_string(), scale_pct: 100, hint: "on".to_string(), toy: "yarn".to_string(), hint_color: "default".to_string(), hint_outline: "#FF3B30".to_string(), hint_fill: "#FFFFFF".to_string(), trail: "normal".to_string(), hint_shape: "".to_string(), coat: "black".to_string() } }
}
fn norm_coat(raw: &str) -> Option<String> {
    let c = raw.trim().to_lowercase();
    match c.as_str() {
        "black" | "orange" | "calico" | "ragdoll" | "tabby" | "siamese" | "abyssinian" | "blue" => Some(c),
        _ => None,
    }
}
fn read_reg_settings(reg_id: &str) -> Option<Settings> {
    let sub = format!("Software\\JadeCursor\\Companion\\Settings\\{}", reg_id);
    let mut s = Settings::default();
    let mut any = false;
    if let Some(m) = reg_str(&sub, "Mode") {
        let m = m.trim().to_lowercase();
        if m == "replace" || m == "follow" { s.mode = m; any = true; }
    }
    if let Some(sc) = reg_dword(&sub, "Scale") { s.scale_pct = (sc as i32).clamp(50, 200); any = true; }
    if let Some(h) = reg_str(&sub, "HotspotHint") {
        let h = h.trim().to_lowercase();
        if h == "off" { s.hint = "off".to_string(); any = true; }
        else if h == "on" || h == "auto" || h == "always" { s.hint = "on".to_string(); any = true; }
    }
    if let Some(t) = reg_str(&sub, "Prop_toy") {
        s.toy = norm_toy(&t);
        any = true;
    }
    if let Some(hc) = reg_str(&sub, "HintColor") {
        let hc = hc.trim().to_lowercase();
        if hc == "default" || hc == "custom" || hc == "contrast" { s.hint_color = hc; any = true; }
    }
    if let Some(ho) = reg_str(&sub, "HintOutline") { if parse_hex(&ho).is_some() { s.hint_outline = ho.trim().to_string(); any = true; } }
    if let Some(hf) = reg_str(&sub, "HintFill") { if parse_hex(&hf).is_some() { s.hint_fill = hf.trim().to_string(); any = true; } }
    if let Some(tr) = reg_str(&sub, "Prop_trail") {
        let tr = tr.trim().to_lowercase();
        if tr == "short" || tr == "normal" || tr == "long" { s.trail = tr; any = true; }
    }
    if let Some(hs) = reg_str(&sub, "HintShape") {
        let hs = hs.trim().to_lowercase();
        if hs == "default" || hs == "ring" || hs == "star" { s.hint_shape = hs; any = true; }
    }
    if let Some(ct) = reg_str(&sub, "Prop_coat") {
        if let Some(c) = norm_coat(&ct) { s.coat = c; any = true; }
    }
    if any { Some(s) } else { None }
}

// ================= Main =================
fn main() {
    unsafe { SetProcessDPIAware(); timeBeginPeriod(1); }
    let pid_self = unsafe { GetCurrentProcessId() };
    let tid_main = unsafe { GetCurrentThreadId() };

    // ---- args ----
    let mut reg_id = String::from("cat-cursor");
    let mut status_path: Option<PathBuf> = None;
    let mut log_path: Option<PathBuf> = None;
    let mut owner_pid: u32 = 0;
    let mut exit_after_ms: u64 = 0;
    let mut watch_reg = false;
    let mut cli_mode: Option<String> = None;
    let mut cli_scale: Option<i32> = None;
    let mut cli_hint: Option<String> = None;
    let mut cli_toy: Option<String> = None;
    let mut cli_hint_color: Option<String> = None;
    let mut cli_outline: Option<String> = None;
    let mut cli_fill: Option<String> = None;
    let mut cli_trail: Option<String> = None;
    let mut cli_hintshape: Option<String> = None;
    let mut cli_coat: Option<String> = None;
    let mut cli_calm = false;
    let mut cli_cat_clip: Option<String> = None;
    let mut cli_cat_clip_delay: u64 = 700;
    let mut cli_comp_dir: Option<String> = None;
    let mut start_x: Option<i32> = None;
    let mut start_y: Option<i32> = None;
    let mut restore_only = false;
    let mut dump_dir: Option<PathBuf> = None;
    let mut sim_name: Option<String> = None;
    let mut dump_frames_dir: Option<PathBuf> = None;
    let mut dump_interval_ms: u64 = 80;
    let mut autocast_ms: u64 = 0;
    let mut preview_rect: Option<(i32, i32, i32, i32)> = None;
    let mut cli_life_fast: i64 = 0;
    let mut preview_hwnd: isize = 0;
    let mut hint_demo = false;
    let args: Vec<String> = env::args().collect();
    let mut i = 1;
    while i < args.len() {
        let a = args[i].as_str();
        match a {
            "--mode" if i + 1 < args.len() => { cli_mode = Some(args[i + 1].to_lowercase()); i += 1; }
            "--scale" if i + 1 < args.len() => { cli_scale = args[i + 1].parse::<i32>().ok().map(|v| v.clamp(50, 200)); i += 1; }
            "--hint" if i + 1 < args.len() => { cli_hint = Some(args[i + 1].to_lowercase()); i += 1; }
            "--toy" if i + 1 < args.len() => { cli_toy = Some(args[i + 1].to_lowercase()); i += 1; }
            "--hintcolor" if i + 1 < args.len() => { cli_hint_color = Some(args[i + 1].to_lowercase()); i += 1; }
            "--outline" if i + 1 < args.len() => { cli_outline = Some(args[i + 1].clone()); i += 1; }
            "--fill" if i + 1 < args.len() => { cli_fill = Some(args[i + 1].clone()); i += 1; }
            "--trail" if i + 1 < args.len() => { cli_trail = Some(args[i + 1].to_lowercase()); i += 1; }
            "--hintshape" if i + 1 < args.len() => { cli_hintshape = Some(args[i + 1].to_lowercase()); i += 1; }
            "--coat" if i + 1 < args.len() => { cli_coat = Some(args[i + 1].to_lowercase()); i += 1; }
            "--calm" => { cli_calm = true; }
            "--cat-clip" if i + 1 < args.len() => { cli_cat_clip = Some(args[i + 1].to_lowercase()); i += 1; }
            "--cat-clip-delay" if i + 1 < args.len() => { cli_cat_clip_delay = args[i + 1].parse().unwrap_or(700); i += 1; }
            "--comp-dir" if i + 1 < args.len() => { cli_comp_dir = Some(args[i + 1].clone()); i += 1; }
            "--reg-id" if i + 1 < args.len() => { reg_id = args[i + 1].clone(); i += 1; }
            "--status" if i + 1 < args.len() => { status_path = Some(PathBuf::from(&args[i + 1])); i += 1; }
            "--log" if i + 1 < args.len() => { log_path = Some(PathBuf::from(&args[i + 1])); i += 1; }
            "--owner-pid" if i + 1 < args.len() => { owner_pid = args[i + 1].parse().unwrap_or(0); i += 1; }
            "--exit-after" if i + 1 < args.len() => { exit_after_ms = args[i + 1].parse().unwrap_or(0); i += 1; }
            "--x" if i + 1 < args.len() => { start_x = args[i + 1].parse().ok(); i += 1; }
            "--y" if i + 1 < args.len() => { start_y = args[i + 1].parse().ok(); i += 1; }
            "--watch-reg" => { watch_reg = true; }
            "--restore" => { restore_only = true; }
            "--dump" if i + 1 < args.len() => { dump_dir = Some(PathBuf::from(&args[i + 1])); i += 1; }
            "--sim" if i + 1 < args.len() => { sim_name = Some(args[i + 1].to_lowercase()); i += 1; }
            "--dump-frames" if i + 1 < args.len() => { dump_frames_dir = Some(PathBuf::from(&args[i + 1])); i += 1; }
            "--dump-interval" if i + 1 < args.len() => { dump_interval_ms = args[i + 1].parse().unwrap_or(80).max(16); i += 1; }
            "--autocast" if i + 1 < args.len() => { autocast_ms = args[i + 1].parse().unwrap_or(0); i += 1; }
            "--preview" if i + 4 < args.len() => {
                let x = args[i + 1].parse::<i32>().unwrap_or(0);
                let y = args[i + 2].parse::<i32>().unwrap_or(0);
                let w = args[i + 3].parse::<i32>().unwrap_or(640).max(64);
                let h = args[i + 4].parse::<i32>().unwrap_or(400).max(64);
                preview_rect = Some((x, y, w, h)); i += 4;
            }
            "--preview-hwnd" if i + 1 < args.len() => { preview_hwnd = args[i + 1].parse::<isize>().unwrap_or(0); i += 1; }
            "--hint-demo" => { hint_demo = true; }
            "--life-fast" if i + 1 < args.len() => { cli_life_fast = args[i + 1].parse().unwrap_or(0); i += 1; }
            _ => {}
        }
        i += 1;
    }
    let log = Logger::new(log_path);
    {
        let lp = log.path.clone();
        std::panic::set_hook(Box::new(move |info| {
            let l = Logger::new(lp.clone());
            l.log(&format!("PANIC {}", info));
        }));
    }
    log.log(&format!("start pid={} args={}", pid_self, args[1..].join(" ")));
    if restore_only { restore_all(&log); return; }

    // ---- settings ----
    let mut settings = read_reg_settings(&reg_id).unwrap_or_default();
    if let Some(ref m) = cli_mode { if m == "replace" || m == "follow" { settings.mode = m.clone(); } }
    if let Some(sc) = cli_scale { settings.scale_pct = sc; }
    if let Some(ref h) = cli_hint {
        if h == "off" { settings.hint = "off".to_string(); }
        else if h == "on" || h == "auto" || h == "always" { settings.hint = "on".to_string(); }
    }
    if let Some(ref t) = cli_toy { settings.toy = norm_toy(t); }
    if let Some(ref hc) = cli_hint_color { if hc == "default" || hc == "custom" || hc == "contrast" { settings.hint_color = hc.clone(); } }
    if let Some(ref ho) = cli_outline { if parse_hex(ho).is_some() { settings.hint_outline = ho.trim().to_string(); } }
    if let Some(ref hf) = cli_fill { if parse_hex(hf).is_some() { settings.hint_fill = hf.trim().to_string(); } }
    if let Some(ref tr) = cli_trail { if tr == "short" || tr == "normal" || tr == "long" { settings.trail = tr.clone(); } }
    if let Some(ref hs) = cli_hintshape { if hs == "default" || hs == "ring" || hs == "star" { settings.hint_shape = hs.clone(); } }
    if let Some(ref ct) = cli_coat { if let Some(c) = norm_coat(ct) { settings.coat = c; } }
    let sim_mode = sim_name.is_some();
    if sim_mode && preview_rect.is_none() { preview_rect = Some((0, 0, 480, 480)); }
    let preview_mode = preview_rect.is_some();
    let (stage_x, stage_y, stage_w, stage_h) = preview_rect.unwrap_or((0, 0, 1, 1));
    if preview_mode { settings.mode = "follow".to_string(); }

    // Multi-monitor: the companion world spans the entire virtual screen (all monitors), not just the primary
    // one. Windows (system DPI aware) presents consistent virtualized coordinates across monitors of mixed DPI.
    let (vs_x, vs_y, screen_w, screen_h) = if preview_mode {
        (0, 0, unsafe { GetSystemMetrics(0) }.max(640), unsafe { GetSystemMetrics(1) }.max(480))
    } else {
        let vx = unsafe { GetSystemMetrics(76) };
        let vy = unsafe { GetSystemMetrics(77) };
        let vw = unsafe { GetSystemMetrics(78) }.max(640);
        let vh = unsafe { GetSystemMetrics(79) }.max(480);
        if vw < unsafe { GetSystemMetrics(0) }.max(640) || vh < unsafe { GetSystemMetrics(1) }.max(480) {
            (0, 0, unsafe { GetSystemMetrics(0) }.max(640), unsafe { GetSystemMetrics(1) }.max(480))
        } else { (vx, vy, vw, vh) }
    };
    let dpi = unsafe { GetDpiForSystem() } as f64;
    let dpi_scale = dpi / 96.0;

    let win_units = if reg_id.eq_ignore_ascii_case("cat-cursor") { 300.0 } else { 340.0 };
    let eff_scale = |pct: i32| -> f64 { 1.15 * dpi_scale * (pct as f64) / 100.0 };
    let win_size = |pct: i32| -> i32 { ((win_units * eff_scale(pct)).round() as i32).clamp(240, 900) };
    let mut cur_scale = eff_scale(settings.scale_pct);
    let mut win_w = if preview_mode { stage_w } else { win_size(settings.scale_pct) };
    let mut win_h = if preview_mode { stage_h } else { win_w };

    // ---- V8 + original engine ----
    let platform = v8::new_default_platform(2, false).make_shared();
    v8::V8::initialize_platform(platform);
    v8::V8::initialize();
    let isolate = &mut v8::Isolate::new(v8::CreateParams::default());
    v8::scope!(let handle_scope, isolate);
    let context = v8::Context::new(handle_scope, Default::default());
    let scope = &mut v8::ContextScope::new(handle_scope, context);

    macro_rules! eval {
        ($scope:expr, $code:expr) => {{
            let s = match v8::String::new($scope, $code) { Some(v) => v, None => { log.log("v8 string alloc failed"); std::process::exit(4); } };
            let sc = match v8::Script::compile($scope, s, None) { Some(v) => v, None => { log.log("v8 compile failed"); std::process::exit(4); } };
            sc.run($scope)
        }};
    }
    macro_rules! get_fn {
        ($scope:expr, $obj:expr, $name:expr) => {{
            let k = v8::String::new($scope, $name).unwrap();
            let v = $obj.get($scope, k.into()).unwrap();
            let f: v8::Local<v8::Function> = v.try_into().unwrap();
            f
        }};
    }
    macro_rules! call_fn {
        ($scope:expr, $f:expr, $recv:expr $(, $arg:expr)* $(,)?) => {{
            let mut args: Vec<v8::Local<v8::Value>> = Vec::new();
            $( args.push($arg); )*
            $f.call($scope, $recv, &args)
        }};
    }

    let t_v8 = Instant::now();
    let builtin_cat = reg_id.eq_ignore_ascii_case("cat-cursor");
    let comp_key = format!("Software\\JadeCursor\\Companions\\{}", reg_id);
    let comp_root: String;
    let (src, src_kind, hint_style, atlas_info) = if builtin_cat {
        let hs = reg_str(&comp_key, "HintStyle").unwrap_or_else(|| "ring".to_string());
        comp_root = String::new();
        (format!("{}\n;\n{}\n;\n{}", include_str!("../js/engine.js"), include_str!("../js/coats.js"), include_str!("../js/runtime.js")), "builtin-cat".to_string(), hs, None)
    } else {
        let root = cli_comp_dir.clone().or_else(|| reg_str(&comp_key, "Root")).unwrap_or_default();
        comp_root = root.clone();
        let manifest = fs::read_to_string(PathBuf::from(&root).join("companion.json")).unwrap_or_default();
        let main_name = reg_str(&comp_key, "Main").filter(|s| !s.trim().is_empty())
            .or_else(|| json_str_field(&manifest, "main"))
            .unwrap_or_else(|| "companion.js".to_string());
        let hs = reg_str(&comp_key, "HintStyle").filter(|s| !s.trim().is_empty())
            .or_else(|| json_str_field(&manifest, "hint"))
            .unwrap_or_else(|| "ring".to_string());
        let atl = json_str_field(&manifest, "atlas").map(|name| {
            let cols = json_num_field(&manifest, "cols").unwrap_or(8.0).round().max(1.0) as u32;
            let rows = json_num_field(&manifest, "rows").unwrap_or(1.0).round().max(1.0) as u32;
            (PathBuf::from(&root).join(name), cols, rows)
        });
        let p = PathBuf::from(&root).join(&main_name);
        match fs::read_to_string(&p) {
            Ok(v) => (v, format!("external:{}", p.display()), hs, atl),
            Err(e) => { log.log(&format!("companion js read failed: {} ({})", p.display(), e)); std::process::exit(5); }
        }
    };
    let source = v8::String::new(scope, &src).unwrap();
    let script = match v8::Script::compile(scope, source, None) {
        Some(v) => v,
        None => { log.log("engine compile failed"); std::process::exit(4); }
    };
    if script.run(scope).is_none() {
        log.log("engine eval failed");
        std::process::exit(5);
    }
    let rt_val = eval!(scope, "globalThis.__rt").unwrap();
    let rt_obj: v8::Local<v8::Object> = rt_val.try_into().unwrap();
    let recv_val: v8::Local<v8::Value> = rt_obj.into();
    let fn_resize = get_fn!(scope, rt_obj, "resize");
    let fn_next = get_fn!(scope, rt_obj, "next");
    let fn_move = get_fn!(scope, rt_obj, "move");
    let fn_press = get_fn!(scope, rt_obj, "press");
    let fn_scroll = get_fn!(scope, rt_obj, "scroll");
    let fn_grab = get_fn!(scope, rt_obj, "grabH");
    let fn_drop = get_fn!(scope, rt_obj, "drop");
    let fn_settoy = get_fn!(scope, rt_obj, "setToy");
    let fn_pdown = get_fn!(scope, rt_obj, "pointerDown");
    let fn_pup = get_fn!(scope, rt_obj, "pointerUp");
    let fn_setopt = get_fn!(scope, rt_obj, "setSetting");
    let s_left: v8::Local<v8::Value> = v8::String::new(scope, "left").unwrap().into();
    let s_right: v8::Local<v8::Value> = v8::String::new(scope, "right").unwrap().into();
    let s_both: v8::Local<v8::Value> = v8::String::new(scope, "both").unwrap().into();

    let init_x = start_x.unwrap_or(if preview_mode { stage_w / 2 } else { (unsafe { GetSystemMetrics(0) } / 2 - vs_x).clamp(0, screen_w - 1) });
    let init_y = start_y.unwrap_or(if preview_mode { (stage_h as f64 * 0.55) as i32 } else { ((unsafe { GetSystemMetrics(1) } as f64 * 0.55) as i32 - vs_y).clamp(0, screen_h - 1) });
    let init_code = format!(
        "globalThis.__rt.init({{x:{},y:{},scale:{},bw:{},bh:{},w:{},h:{},preview:{}}}); 'ok'",
        init_x, init_y,
        cur_scale,
        if preview_mode { stage_w } else { screen_w },
        if preview_mode { stage_h } else { screen_h },
        win_w, win_h, if preview_mode { 1 } else { 0 }
    );
    if eval!(scope, &init_code).is_none() { log.log("rt init failed"); std::process::exit(6); }
    let f_k = v8::String::new(scope, "f32buf").unwrap();
    let f_val = rt_obj.get(scope, f_k.into()).unwrap();
    let f_ab: v8::Local<v8::ArrayBuffer> = f_val.try_into().unwrap();
    let f_ptr = f_ab.data().unwrap().as_ptr() as *const f32;
    let f_cap = f_ab.byte_length() / 4;
    let b_k = v8::String::new(scope, "btoybuf").unwrap();
    let b_val = rt_obj.get(scope, b_k.into()).unwrap();
    let b_ab: v8::Local<v8::ArrayBuffer> = b_val.try_into().unwrap();
    let b_ptr = b_ab.data().unwrap().as_ptr() as *const f32;
    let b_cap = b_ab.byte_length() / 4;
    {
        let toy_v: v8::Local<v8::Value> = v8::String::new(scope, &settings.toy).unwrap().into();
        let _ = call_fn!(scope, fn_settoy, recv_val, toy_v);
        let k_v: v8::Local<v8::Value> = v8::String::new(scope, "trail").unwrap().into();
        let v_v: v8::Local<v8::Value> = v8::String::new(scope, &settings.trail).unwrap().into();
        let _ = call_fn!(scope, fn_setopt, recv_val, k_v, v_v);
        let ck: v8::Local<v8::Value> = v8::String::new(scope, "coat").unwrap().into();
        let cv: v8::Local<v8::Value> = v8::String::new(scope, &settings.coat).unwrap().into();
        let _ = call_fn!(scope, fn_setopt, recv_val, ck, cv);
        if cli_calm {
            let kk: v8::Local<v8::Value> = v8::String::new(scope, "calm").unwrap().into();
            let kv: v8::Local<v8::Value> = v8::String::new(scope, "1").unwrap().into();
            let _ = call_fn!(scope, fn_setopt, recv_val, kk, kv);
        }
        if cli_life_fast > 1 {
            let lk: v8::Local<v8::Value> = v8::String::new(scope, "lifeFast").unwrap().into();
            let lv: v8::Local<v8::Value> = v8::String::new(scope, &cli_life_fast.to_string()).unwrap().into();
            let _ = call_fn!(scope, fn_setopt, recv_val, lk, lv);
        }
    }
    log.log(&format!("v8 ready initMs={} kind={} engineJs={}B win={}x{} effScale={:.3} fbufFloats={} toy={} coat={} hintStyle={} trail={}", t_v8.elapsed().as_millis(), src_kind, src.len(), win_w, win_h, cur_scale, f_cap, settings.toy, settings.coat, hint_style, settings.trail));

    // ---- window ----
    let hwnd = unsafe {
        let hinst = GetModuleHandleW(ptr::null());
        let class_name = wide("JadeCursorCompanionW");
        let title = wide("JadeCursorCompanion");
        let wc = WNDCLASSW {
            style: 0, lpfnWndProc: Some(wnd_proc), cbClsExtra: 0, cbWndExtra: 0, hInstance: hinst,
            hIcon: ptr::null_mut(), hCursor: ptr::null_mut(), hbrBackground: ptr::null_mut(),
            lpszMenuName: ptr::null(), lpszClassName: class_name.as_ptr(),
        };
        RegisterClassW(&wc);
        let ex = 0x00080000u32 | 0x00000020u32 | 0x00000080u32 | 0x08000000u32 | 0x00000008u32;
        let h = CreateWindowExW(ex, class_name.as_ptr(), title.as_ptr(), 0x80000000u32, -32000, -32000, win_w, win_h, ptr::null_mut(), ptr::null_mut(), hinst, ptr::null_mut());
        if h.is_null() { log.log("CreateWindowExW failed"); std::process::exit(7); }
        ShowWindow(h, 8); // SW_SHOWNA
        WTSRegisterSessionNotification(h, 0);
        h
    };

    let mut raster = Raster::new(win_w as u32, win_h as u32);
    let mut atlas_loaded = false;
    if let Some((ref ap, cols, rows)) = atlas_info {
        match fs::read(ap) {
            Ok(bytes) => { atlas_loaded = raster.set_atlas_png(&bytes, cols, rows); if !atlas_loaded { log.log(&format!("atlas decode failed: {}", ap.display())); } }
            Err(e) => { log.log(&format!("atlas read failed: {} ({})", ap.display(), e)); }
        }
    }
    {
        let k_v: v8::Local<v8::Value> = v8::String::new(scope, "atlas").unwrap().into();
        let v_v: v8::Local<v8::Value> = v8::String::new(scope, if atlas_loaded { "1" } else { "0" }).unwrap().into();
        let _ = call_fn!(scope, fn_setopt, recv_val, k_v, v_v);
    }
    let _ = &comp_root;
    let mut dib = Dib::new(win_w, win_h).expect("dib");
    let mut tick_w = win_w; let mut tick_h = win_h;

    // up to 4 layered overlay windows for the enabled toys (yarn / paper / bird / butterfly)
    struct ToySlot { hwnd: HWND, raster: Raster, dib: Dib, w: i32, h: i32, shown: bool, front: bool }
    let mut toy_slots: Vec<ToySlot> = Vec::new();
    for slot_i in 0..4 {
        let title_s = if slot_i == 0 { "JadeCursorCompanionBall".to_string() } else { format!("JadeCursorCompanionBall{}", slot_i + 1) };
        let hwnd_s = unsafe {
            let hinst = GetModuleHandleW(ptr::null());
            let class_name = wide("JadeCursorCompanionW");
            let title = wide(&title_s);
            let ex = 0x00080000u32 | 0x00000020u32 | 0x00000080u32 | 0x08000000u32 | 0x00000008u32;
            CreateWindowExW(ex, class_name.as_ptr(), title.as_ptr(), 0x80000000u32, -32000, -32000, 200, 200, ptr::null_mut(), ptr::null_mut(), hinst, ptr::null_mut())
        };
        toy_slots.push(ToySlot { hwnd: hwnd_s, raster: Raster::new_ss(200, 200, 2), dib: Dib::new(200, 200).expect("toy dib"), w: 200, h: 200, shown: false, front: false });
    }
    let mut left_is_toy = false;

    // third layered window: hotspot hint (laser-dot / wand / star marker that tracks the cursor anywhere on screen)
    let hint_side: i32 = ((96.0 * dpi_scale) as i32).max(96);
    let hint_hwnd = unsafe {
        let hinst = GetModuleHandleW(ptr::null());
        let class_name = wide("JadeCursorCompanionW");
        let title = wide("JadeCursorCompanionHint");
        let ex = 0x00080000u32 | 0x00000020u32 | 0x00000080u32 | 0x08000000u32 | 0x00000008u32;
        CreateWindowExW(ex, class_name.as_ptr(), title.as_ptr(), 0x80000000u32, -32000, -32000, hint_side, hint_side, ptr::null_mut(), ptr::null_mut(), hinst, ptr::null_mut())
    };
    let mut hint_dib = Dib::new(hint_side, hint_side).expect("hint dib");
    let mut hint_pm: Option<tiny_skia::Pixmap> = None;
    let mut hint_bgra: Vec<u8> = Vec::new();
    let mut hint_shown = false;
    let mut star_down = false; let mut star_charge: f32 = 0.0; let mut star_pulse: f32 = 1.0; let mut star_last = Instant::now();

    let hook = unsafe { SetWindowsHookExW(14, Some(mouse_hook), GetModuleHandleW(ptr::null()), 0) };
    log.log(&format!("hook={}", if hook.is_null() { 0 } else { 1 }));

    // owner watch
    if owner_pid > 0 {
        let lp = log.path.clone();
        std::thread::spawn(move || {
            unsafe {
                let h = OpenProcess(0x00100000, 0, owner_pid);
                if !h.is_null() {
                    WaitForSingleObject(h, 0xFFFFFFFF);
                    CloseHandle(h);
                }
                let l = Logger::new(lp);
                l.log("owner exited -> restoring cursors");
                restore_all(&l);
                PostThreadMessageW(tid_main, 0x0012, 0, 0);
            }
        });
    }

    // ---- loop state ----
    let mut held = false;
    let mut last_hold_boost = Instant::now();
    let mut suspended = false;
    let mut was_suspended_for_status = false;
    let mut cur_x = 0i32; let mut cur_y = 0i32; let mut has_cursor = false;
    let mut left_down = false; let mut dragging = false; let mut down_x = 0i32; let mut down_y = 0i32;
    let mut state = String::from("idle");
    let mut hint_hidden_js = false;
    let mut ox = 0i32; let mut oy = 0i32;
    let mut frames: u64 = 0;
    let mut fps: f64 = 0.0; let mut fps_win_start = Instant::now(); let mut fps_win_frames: u64 = 0;
    let mut last_status = Instant::now() - Duration::from_secs(10);
    let mut last_reg_poll = Instant::now() - Duration::from_secs(10);
    let mut last_desktop_poll = Instant::now() - Duration::from_secs(10);
    let mut last_fs_poll = Instant::now() - Duration::from_secs(10);
    let mut desktop_ok = true; let mut fullscreen = false;
    let mut last_frame = Instant::now();
    let mut last_top_boost = Instant::now() - Duration::from_secs(1);
    let mut quit = false;
    let mut last_events_poll = Instant::now();
    let t_start = Instant::now();
    let mut reg_fail_logged = false;
    let mut sleep_skip = false;
    let mut toys_busy = false;
    let mut autocast_done = false;
    let mut miss_up_frames: u8 = 0;
    let mut menu_open = false;
    let mut menu_insert: HWND = ptr::null_mut();
    let mut toys_hidden_menu = false;
    let mut menu_k: f64 = 1.0;
    let mut disp_scale = cur_scale;
    let mut last_menu_poll = Instant::now() - Duration::from_secs(1);
    let mut dump_next = Instant::now();
    let mut dump_idx: u32 = 0;
    let mut cat_clip_sent = false;
    if let Some(ref dd) = dump_frames_dir {
        let _ = fs::create_dir_all(dd);
        let _ = fs::write(dd.join("frames.csv"), "idx,t_ms,state,w,h\n");
    }
    let mut sim_last = (-99999i32, -99999i32);
    let mut sim_fired = [false; 12];
    let mut hint_out_cache: ([u8; 3], [u8; 3]) = ([255, 255, 255], [255, 59, 48]);
    let mut hint_bg_at = Instant::now() - Duration::from_secs(5);
    let mut hint_bg_pos: (i32, i32) = (-99999, -99999);
    let mut ptr_seen = false;
    let mut ptr_moved = false;
    let mut ptr_x = 0i32; let mut ptr_y = 0i32;
    let mut last_preview_poll = Instant::now();

    while !quit {
        // pump messages
        unsafe {
            let mut msg: MSG = std::mem::zeroed();
            loop {
                if PeekMessageW(&mut msg, ptr::null_mut(), 0, 0, 1) == 0 { break; }
                if msg.message == 0x0012 { quit = true; break; }
                TranslateMessage(&msg);
                DispatchMessageW(&msg);
            }
        }
        if quit { break; }
        if exit_after_ms > 0 && t_start.elapsed().as_millis() as u64 > exit_after_ms { break; }
        if !cat_clip_sent && cli_cat_clip.is_some() && t_start.elapsed().as_millis() as u64 >= cli_cat_clip_delay {
            cat_clip_sent = true;
            let nm = cli_cat_clip.clone().unwrap_or_default();
            let k_v: v8::Local<v8::Value> = v8::String::new(scope, "catClip").unwrap().into();
            let v_v: v8::Local<v8::Value> = v8::String::new(scope, &nm).unwrap().into();
            let _ = call_fn!(scope, fn_setopt, recv_val, k_v, v_v);
        }
        if preview_mode && preview_hwnd != 0 && last_preview_poll.elapsed() >= Duration::from_millis(300) {
            last_preview_poll = Instant::now();
            if unsafe { IsWindow(preview_hwnd as HWND) } == 0 { log.log("preview window closed -> exit"); quit = true; }
        }
        if quit { break; }

        // periodic settings poll
        if watch_reg && last_reg_poll.elapsed() >= Duration::from_millis(500) {
            last_reg_poll = Instant::now();
            if let Some(en) = reg_dword("Software\\JadeCursor\\Companion", "Enabled") {
                if en == 0 { log.log("registry disabled -> exit"); quit = true; }
            }
            if let Some(act) = reg_str("Software\\JadeCursor\\Companion", "Active") {
                let a = act.trim();
                if !a.is_empty() && a != reg_id { log.log("registry active changed -> exit"); quit = true; }
            }
            if quit { break; }
            if let Some(rs) = read_reg_settings(&reg_id) {
                if !reg_fail_logged { log.log("registry settings found"); reg_fail_logged = true; }
                let mut changed = false;
                if cli_mode.is_none() && rs.mode != settings.mode { settings.mode = rs.mode; changed = true; }
                if cli_scale.is_none() && rs.scale_pct != settings.scale_pct { settings.scale_pct = rs.scale_pct; changed = true; }
                if cli_hint.is_none() && rs.hint != settings.hint { settings.hint = rs.hint; changed = true; }
                if cli_toy.is_none() && rs.toy != settings.toy { settings.toy = rs.toy; changed = true; }
                if cli_hint_color.is_none() && rs.hint_color != settings.hint_color { settings.hint_color = rs.hint_color; changed = true; }
                if cli_outline.is_none() && rs.hint_outline != settings.hint_outline { settings.hint_outline = rs.hint_outline; changed = true; }
                if cli_fill.is_none() && rs.hint_fill != settings.hint_fill { settings.hint_fill = rs.hint_fill; changed = true; }
                if cli_trail.is_none() && rs.trail != settings.trail { settings.trail = rs.trail; changed = true; }
                if cli_hintshape.is_none() && rs.hint_shape != settings.hint_shape { settings.hint_shape = rs.hint_shape; changed = true; }
                let mut coat_changed = false;
                if cli_coat.is_none() && rs.coat != settings.coat { settings.coat = rs.coat.clone(); changed = true; coat_changed = true; }
                if changed {
                    let ns = eff_scale(settings.scale_pct); let ws = win_size(settings.scale_pct);
                    if ws != win_w {
                        cur_scale = ns; win_w = ws; win_h = ws;
                        raster.resize(win_w as u32, win_h as u32);
                        dib.free();
                        dib = Dib::new(win_w, win_h).expect("dib resize");
                        tick_w = win_w; tick_h = win_h;
                    } else if (ns - cur_scale).abs() > 0.0001 {
                        cur_scale = ns;
                    }
                    disp_scale = cur_scale * menu_k;
                    let _ = call_fn!(scope, fn_resize, recv_val, v8::Number::new(scope, win_w as f64).into(), v8::Number::new(scope, win_h as f64).into(), v8::Number::new(scope, disp_scale).into());
                    {
                        let toy_v: v8::Local<v8::Value> = v8::String::new(scope, &settings.toy).unwrap().into();
                        let _ = call_fn!(scope, fn_settoy, recv_val, toy_v);
                        let k_v: v8::Local<v8::Value> = v8::String::new(scope, "trail").unwrap().into();
                        let v_v: v8::Local<v8::Value> = v8::String::new(scope, &settings.trail).unwrap().into();
                        let _ = call_fn!(scope, fn_setopt, recv_val, k_v, v_v);
                        if coat_changed {
                            let ck: v8::Local<v8::Value> = v8::String::new(scope, "coat").unwrap().into();
                            let cv: v8::Local<v8::Value> = v8::String::new(scope, &settings.coat).unwrap().into();
                            let _ = call_fn!(scope, fn_setopt, recv_val, ck, cv);
                        }
                    }
                    log.log(&format!("settings applied mode={} scale={}% hint={} toy={} hintColor={} trail={} hintShape={} coat={} eff={:.3} win={}", settings.mode, settings.scale_pct, settings.hint, settings.toy, settings.hint_color, settings.trail, settings.hint_shape, settings.coat, cur_scale, win_w));
                }
            }
        }

        // periodic desktop / fullscreen checks
        if last_desktop_poll.elapsed() >= Duration::from_millis(700) {
            last_desktop_poll = Instant::now();
            desktop_ok = is_default_desktop() && !wts_session_locked();
        }
        if last_fs_poll.elapsed() >= Duration::from_millis(500) {
            last_fs_poll = Instant::now();
            fullscreen = is_fullscreen_foreground();
        }
        let lock_susp = unsafe { LOCK_SUSPENDED };
        let now_susp = !preview_mode && (!desktop_ok || fullscreen || lock_susp);
        // hotspot hint on (or replace mode / preview) suppresses the system cursor theme: only hint + companion show
        let want_replace = preview_mode || settings.mode == "replace" || settings.hint != "off";
        if now_susp {
            if !suspended {
                suspended = true;
                if held { restore_all(&log); held = false; }
                unsafe {
                    ShowWindow(hwnd, 0);
                    for ts in toy_slots.iter() { if ts.shown && !ts.hwnd.is_null() { ShowWindow(ts.hwnd, 0); } }
                    if hint_shown && !hint_hwnd.is_null() { ShowWindow(hint_hwnd, 0); }
                }
                for ts in toy_slots.iter_mut() { ts.shown = false; ts.front = false; }
                hint_shown = false;
                log.log(&format!("suspended (desktopOk={} fullscreen={} lock={})", desktop_ok, fullscreen, lock_susp));
            }
            if let Some(ref sp) = status_path {
                let (ws, _privm) = mem_info();
                let txt = format!(
                    "pid={}\nmode={}\nscale={}\nhint={}\nholdsCursor=0\nsuspended=1\nstate=suspended\nframes={}\nfps={:.1}\nuptimeMs={}\nox={}\noy={}\nwsMB={:.1}\n",
                    pid_self, settings.mode, settings.scale_pct, settings.hint, frames, fps, t_start.elapsed().as_millis(), ox, oy, ws
                );
                let tmp = sp.with_extension("tmp");
                if fs::write(&tmp, &txt).is_ok() { let _ = fs::rename(&tmp, sp); }
                last_status = Instant::now();
            }
            std::thread::sleep(Duration::from_millis(16));
            last_frame = Instant::now();
            continue;
        } else if suspended {
            suspended = false;
            unsafe { ShowWindow(hwnd, 8); }
            last_frame = Instant::now();
            log.log("resumed");
        }
        // cursor hide policy
        if want_replace {
            if !held {
                let ok = hide_all(&log);
                held = ok > 0;
                last_hold_boost = Instant::now();
                if held { log.log("cursor hidden (hint/replace/preview) -> holdsCursor=1"); }
            } else if last_hold_boost.elapsed() >= Duration::from_millis(450) {
                // keep re-asserting the blank cursors: external SPI_SETCURSORS callers / Windows refreshes can bring the theme cursor back
                last_hold_boost = Instant::now();
                let _ = hide_all_quiet();
            }
        } else if held {
            restore_all(&log);
            held = false;
            log.log("cursor visible -> holdsCursor=0");
        }

        // frame pacing
        let now = Instant::now();
        let elapsed = now.duration_since(last_frame);
        if elapsed < Duration::from_millis(15) {
            std::thread::sleep(Duration::from_millis(1));
            continue;
        }
        let dt = elapsed.as_secs_f64().clamp(1.0 / 240.0, 1.0 / 20.0);
        last_frame = now;
        // menu / submenu awareness: while any menu popup is open, smoothly shrink the companion (0.62x) so it
        // does not cover menu items; restore when the menu closes. Same GUI_INMENUMODE|GUI_POPUPMENUMODE probe
        // used by brocket-cat-cursor's Windows overlay.
        if !preview_mode && !sim_mode {
            if last_menu_poll.elapsed() >= Duration::from_millis(40) {
                last_menu_poll = Instant::now();
                let mut gt: GUITHREADINFO = unsafe { std::mem::zeroed() };
                gt.cbSize = std::mem::size_of::<GUITHREADINFO>() as u32;
                let flags_mo = unsafe { GetGUIThreadInfo(0, &mut gt) } != 0 && (gt.flags & 0x14) != 0;
                let popup = find_visible_popup_menu();
                let shell_mo = if !flags_mo && popup.is_none() { shell_overlay_foreground() } else { false };
                let mo = flags_mo || popup.is_some() || shell_mo;
                let new_insert = if let Some(ph) = popup { ph } else if shell_mo { unsafe { GetForegroundWindow() } } else { ptr::null_mut() };
                menu_insert = if mo { new_insert } else { ptr::null_mut() };
                if mo != menu_open {
                    menu_open = mo;
                    log.log(if mo { "menu open -> shrink companion (0.62x)" } else { "menu closed -> restore companion size" });
                    if !mo { last_top_boost = Instant::now() - Duration::from_secs(1); }
                }
            }
            let target_k = if menu_open { 0.62 } else { 1.0 };
            if (menu_k - target_k).abs() > 0.0004 {
                menu_k += (target_k - menu_k) * (1.0 - (-12.0 * dt).exp());
                if (menu_k - target_k).abs() < 0.0012 { menu_k = target_k; }
            }
            let want_scale = cur_scale * menu_k;
            if (want_scale - disp_scale).abs() > 0.0006 {
                disp_scale = want_scale;
                let _ = call_fn!(scope, fn_resize, recv_val, v8::Number::new(scope, win_w as f64).into(), v8::Number::new(scope, win_h as f64).into(), v8::Number::new(scope, disp_scale).into());
            }
        } else {
            menu_open = false; menu_k = 1.0;
        }
        // keep the companion, toy and hotspot hint at the very top of the topmost band (above taskbar / tray flyouts / other topmost dialogs)
        // while a menu/system overlay is open, tuck the companion just below it so menu items stay readable; the pointer hint stays on top.
        if last_top_boost.elapsed() >= Duration::from_millis(180) {
            last_top_boost = Instant::now();
            unsafe {
                if menu_open {
                    if !menu_insert.is_null() {
                        SetWindowPos(hwnd, menu_insert as isize, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
                    }
                } else {
                    SetWindowPos(hwnd, -1, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
                    for ts in toy_slots.iter() {
                        if ts.shown && !ts.hwnd.is_null() {
                            if ts.front { SetWindowPos(ts.hwnd, -1, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); }
                            else { SetWindowPos(ts.hwnd, hwnd as isize, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); }
                        }
                    }
                }
                if hint_shown && !hint_hwnd.is_null() && !hint_hidden_js {
                    SetWindowPos(hint_hwnd, -1, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
                }
            }
        }

        // synthetic demo driver (deterministic visual verification of fairy states)
        if sim_mode {
            let ems = t_start.elapsed().as_millis() as u64;
            const WP: &[(u64, f64, f64)] = &[
                (0, 240.0, 300.0), (500, 240.0, 300.0), (1300, 70.0, 300.0), (2000, 410.0, 300.0),
                (2500, 410.0, 70.0), (3100, 80.0, 400.0), (4400, 80.0, 400.0), (4600, 90.0, 400.0),
                (5200, 90.0, 400.0), (9500, 90.0, 400.0), (9800, 210.0, 330.0), (10100, 160.0, 200.0),
                (10400, 270.0, 190.0), (10650, 120.0, 280.0), (11200, 260.0, 280.0), (18500, 260.0, 280.0),
                (18800, 320.0, 250.0), (20200, 320.0, 250.0),
            ];
            let mut px = 240.0f64; let mut py = 300.0f64;
            for k in 0..WP.len() - 1 {
                if ems >= WP[k].0 && ems <= WP[k + 1].0 {
                    let span = (WP[k + 1].0 - WP[k].0).max(1) as f64;
                    let u = ((ems - WP[k].0) as f64 / span).clamp(0.0, 1.0);
                    let sm = u * u * (3.0 - 2.0 * u);
                    px = WP[k].1 + (WP[k + 1].1 - WP[k].1) * sm;
                    py = WP[k].2 + (WP[k + 1].2 - WP[k].2) * sm;
                    break;
                }
            }
            if ems >= WP[WP.len() - 1].0 { px = WP[WP.len() - 1].1; py = WP[WP.len() - 1].2; }
            let sx = (px * stage_w as f64 / 480.0).round() as i32;
            let sy = (py * stage_h as f64 / 480.0).round() as i32;
            cur_x = sx; cur_y = sy; has_cursor = true;
            if (sx, sy) != sim_last {
                sim_last = (sx, sy);
                let _ = call_fn!(scope, fn_move, recv_val, v8::Number::new(scope, sx as f64).into(), v8::Number::new(scope, sy as f64).into(), v8::Number::new(scope, ems as f64).into());
            }
            let fire = |idx: usize, on: bool, sim_fired: &mut [bool; 12]| -> bool {
                if on && !sim_fired[idx] { sim_fired[idx] = true; true } else { false }
            };
            if fire(0, ems >= 3200, &mut sim_fired) {
                let _ = call_fn!(scope, fn_press, recv_val, s_left, v8::Number::new(scope, sx as f64).into(), v8::Number::new(scope, sy as f64).into(), v8::Number::new(scope, ems as f64).into());
            }
            if fire(1, ems >= 4600, &mut sim_fired) {
                let _ = call_fn!(scope, fn_press, recv_val, s_right, v8::Number::new(scope, sx as f64).into(), v8::Number::new(scope, sy as f64).into(), v8::Number::new(scope, ems as f64).into());
            }
            for (idx, t) in [(2usize, 5200u64), (3, 5340), (4, 5480)] {
                if fire(idx, ems >= t, &mut sim_fired) {
                    let _ = call_fn!(scope, fn_scroll, recv_val, v8::Number::new(scope, 0.0).into(), v8::Number::new(scope, 120.0).into(), v8::Number::new(scope, ems as f64).into());
                }
            }
            if fire(5, ems >= 9500, &mut sim_fired) {
                let _ = call_fn!(scope, fn_grab, recv_val, v8::Number::new(scope, 2.0).into(), v8::Number::new(scope, 0.0).into());
            }
            if fire(6, ems >= 10480, &mut sim_fired) {
                let _ = call_fn!(scope, fn_drop, recv_val);
            }
        }
        // pointer polling
        let mut p = POINT { x: 0, y: 0 };
        if !sim_mode {
        if preview_mode { has_cursor = false; }
        if unsafe { GetCursorPos(&mut p) } != 0 {
            ptr_x = p.x - vs_x; ptr_y = p.y - vs_y;
            ptr_seen = true;
            let (mx, my) = if preview_mode { (p.x - stage_x, p.y - stage_y) } else { (p.x - vs_x, p.y - vs_y) };
            let inside = !preview_mode || (mx >= 0 && mx < stage_w && my >= 0 && my < stage_h);
            if inside {
                if preview_mode { has_cursor = true; }
                if !ptr_moved {
                    ptr_moved = true; cur_x = mx; cur_y = my;
                    if !preview_mode { has_cursor = true; }
                    let _ = call_fn!(scope, fn_move, recv_val, v8::Number::new(scope, cur_x as f64).into(), v8::Number::new(scope, cur_y as f64).into(), v8::Number::new(scope, unsafe { GetTickCount64() } as f64).into());
                } else if mx != cur_x || my != cur_y {
                    cur_x = mx; cur_y = my;
                    let _ = call_fn!(scope, fn_move, recv_val, v8::Number::new(scope, cur_x as f64).into(), v8::Number::new(scope, cur_y as f64).into(), v8::Number::new(scope, unsafe { GetTickCount64() } as f64).into());
                }
            }
        }
        }
        // hook events (spinlocked copy+clear so a release event arriving during the copy can never be lost)
        let mut evs = [EV0; 128];
        let n_ev = if sim_mode { 0 } else {
            ev_lock();
            let n = unsafe { EVN };
            for k in 0..n { evs[k] = unsafe { EVQ[k] }; }
            unsafe { EVN = 0; }
            ev_unlock();
            n
        };
        if n_ev > 0 {
            for k in 0..n_ev {
                let mut e = evs[k];
                if preview_mode {
                    let ex = e.x - stage_x; let ey = e.y - stage_y;
                    if ex < 0 || ey < 0 || ex >= stage_w || ey >= stage_h { continue; }
                    e.x = ex; e.y = ey;
                } else {
                    e.x -= vs_x; e.y -= vs_y;
                }
                match e.kind {
                    1 => { // LBUTTONDOWN (original fires the left swat on press, drag still grabs toys/stretches after)
                        if left_is_toy {
                            let _ = call_fn!(scope, fn_pup, recv_val, v8::Number::new(scope, cur_x as f64).into(), v8::Number::new(scope, cur_y as f64).into(), v8::Number::new(scope, e.t as f64).into());
                        } else if dragging {
                            let _ = call_fn!(scope, fn_drop, recv_val);
                        }
                        left_down = true; dragging = false; down_x = e.x; down_y = e.y; miss_up_frames = 0;
                        let rv = call_fn!(scope, fn_pdown, recv_val, v8::Number::new(scope, e.x as f64).into(), v8::Number::new(scope, e.y as f64).into(), v8::Number::new(scope, e.t as f64).into());
                        left_is_toy = match rv { Some(v) => v.to_rust_string_lossy(scope) == "toy", None => false };
                        let _ = call_fn!(scope, fn_press, recv_val, s_left, v8::Number::new(scope, e.x as f64).into(), v8::Number::new(scope, e.y as f64).into(), v8::Number::new(scope, e.t as f64).into());
                    }
                    2 => { // LBUTTONUP
                        if left_is_toy {
                            let _ = call_fn!(scope, fn_pup, recv_val, v8::Number::new(scope, e.x as f64).into(), v8::Number::new(scope, e.y as f64).into(), v8::Number::new(scope, e.t as f64).into());
                            left_is_toy = false;
                        } else if left_down && dragging {
                            let _ = call_fn!(scope, fn_drop, recv_val,);
                            dragging = false;
                        }
                        left_down = false; dragging = false;
                    }
                    3 => { // RBUTTONDOWN
                        let _ = call_fn!(scope, fn_press, recv_val, s_right, v8::Number::new(scope, e.x as f64).into(), v8::Number::new(scope, e.y as f64).into(), v8::Number::new(scope, e.t as f64).into());
                    }
                    6 => { // MBUTTONDOWN
                        let _ = call_fn!(scope, fn_press, recv_val, s_both, v8::Number::new(scope, e.x as f64).into(), v8::Number::new(scope, e.y as f64).into(), v8::Number::new(scope, e.t as f64).into());
                    }
                    4 => { // wheel vertical (original desktop forwards -delta so wheel-down rolls like browser wheel-down)
                        let _ = call_fn!(scope, fn_scroll, recv_val, v8::Number::new(scope, 0.0).into(), v8::Number::new(scope, -(e.data as f64)).into(), v8::Number::new(scope, e.t as f64).into());
                    }
                    5 => { // wheel horizontal
                        let _ = call_fn!(scope, fn_scroll, recv_val, v8::Number::new(scope, e.data as f64).into(), v8::Number::new(scope, 0.0).into(), v8::Number::new(scope, e.t as f64).into());
                    }
                    _ => {}
                }
            }
        }
        // safety net: if a LBUTTONUP was missed (hook race / release outside a preview stage / etc.), the cat
        // could stay in the held "stretch" pose or keep carrying a toy forever. Reconcile with the physical
        // button state; after ~6 frames of physical release force drop.
        if !sim_mode && (left_down || dragging || left_is_toy) {
            let phys_down = unsafe { GetAsyncKeyState(0x01) } < 0;
            if !phys_down {
                miss_up_frames = miss_up_frames.saturating_add(1);
                if miss_up_frames >= 6 {
                    let now_ms = unsafe { GetTickCount64() } as f64;
                    if left_is_toy {
                        let _ = call_fn!(scope, fn_pup, recv_val, v8::Number::new(scope, cur_x as f64).into(), v8::Number::new(scope, cur_y as f64).into(), v8::Number::new(scope, now_ms).into());
                        left_is_toy = false;
                    }
                    if dragging { let _ = call_fn!(scope, fn_drop, recv_val); }
                    left_down = false; dragging = false; left_is_toy = false; miss_up_frames = 0;
                    log.log("input: missed left-button release -> forced drop");
                }
            } else { miss_up_frames = 0; }
        } else { miss_up_frames = 0; }
        // drag detection (cat stretch drag; skipped while dragging the yarn toy)
        if autocast_ms > 0 && !autocast_done && t_start.elapsed().as_millis() as u64 >= autocast_ms {
            autocast_done = true;
            let _ = call_fn!(scope, fn_press, recv_val, s_left, v8::Number::new(scope, cur_x as f64).into(), v8::Number::new(scope, cur_y as f64).into(), v8::Number::new(scope, unsafe { GetTickCount64() } as f64).into());
        }
        if left_down && !dragging && !left_is_toy {
            let dx = (cur_x - down_x) as f64; let dy = (cur_y - down_y) as f64;
            if dx * dx + dy * dy > 36.0 {
                dragging = true;
                let _ = call_fn!(scope, fn_grab, recv_val, v8::Number::new(scope, 2.0).into(), v8::Number::new(scope, 0.0).into());
            }
        }

        // JS frame (when sleeping and every toy is at rest, update at 60Hz but only rasterize/present every other frame to cut idle CPU;
        // while any toy is moving/flying/preening keep full 60fps so bird/butterfly motion stays smooth)
        let draw_now = if state == "sleep" && !toys_busy { sleep_skip = !sleep_skip; sleep_skip } else { sleep_skip = false; true };
        let out_val = call_fn!(scope, fn_next, recv_val, v8::Number::new(scope, dt).into(), v8::Boolean::new(scope, draw_now).into());
        let header = match out_val { Some(v) => v.to_rust_string_lossy(scope), None => String::new() };
        if !header.is_empty() && header != "skip" {
            let parts: Vec<&str> = header.split('|').collect();
            let mut n_ops: usize = 0;
            if parts.len() >= 11 {
                state = parts[0].to_string();
                ox = parts[6].parse().unwrap_or(ox);
                oy = parts[7].parse().unwrap_or(oy);
                let rw: i32 = parts[8].parse().unwrap_or(win_w);
                let rh: i32 = parts[9].parse().unwrap_or(win_h);
                n_ops = parts[10].parse().unwrap_or(0);
                if parts.len() >= 14 { toys_busy = parts[13] == "1"; }
                let nh = parts.len() >= 13 && parts[12] == "nh";
                if nh != hint_hidden_js {
                    hint_hidden_js = nh;
                    log.log(if nh { "hint overlay hidden by companion (life away)" } else { "hint overlay shown again" });
                }
                if rw != tick_w || rh != tick_h {
                    tick_w = rw; tick_h = rh;
                    raster.resize(rw as u32, rh as u32);
                    dib.free();
                    dib = Dib::new(rw, rh).expect("dib sync resize");
                }
            }
            if n_ops > f_cap { n_ops = f_cap; }
            let ops: &[f32] = unsafe { std::slice::from_raw_parts(f_ptr, n_ops) };
            raster.rasterize(ops);
            // hotspot hint overlay (own layered window so it stays visible even when the companion chases far away)
            let hint_on = settings.hint != "off" || settings.mode == "replace" || preview_mode;
            let eff_shape = if settings.hint_shape == "star" { "star" } else { "ring" };
            if hint_on && ptr_seen && !sim_mode && !hint_hwnd.is_null() && !hint_hidden_js {
                let (h_out, h_fill) = match settings.hint_color.as_str() {
                    "custom" => (
                        parse_hex(&settings.hint_outline).unwrap_or([255, 59, 48]),
                        parse_hex(&settings.hint_fill).unwrap_or([255, 255, 255]),
                    ),
                    "contrast" => {
                        let moved = (ptr_x - hint_bg_pos.0).abs() > 3 || (ptr_y - hint_bg_pos.1).abs() > 3;
                        if moved || hint_bg_at.elapsed() >= Duration::from_millis(150) {
                            hint_bg_at = Instant::now(); hint_bg_pos = (ptr_x, ptr_y);
                            let bg = sample_bg(vs_x + ptr_x, vs_y + ptr_y).unwrap_or((0, 0, 0));
                            hint_out_cache = contrast_pair(bg);
                        }
                        hint_out_cache
                    }
                    _ => if eff_shape == "star" { ([205, 228, 255], [255, 255, 255]) } else { ([255, 59, 48], [255, 255, 255]) },
                };
                let hs = hint_side;
                let dpi_h = if dpi_scale < 1.0 { 1.0 } else { dpi_scale as f32 };
                let pad_h = ((if eff_shape == "star" { 18.0 } else { 10.0 }) * dpi_h).ceil() as i32;
                let hint_vx = ptr_x.clamp(pad_h, (screen_w - pad_h).max(pad_h));
                let hint_vy = ptr_y.clamp(pad_h, (screen_h - pad_h).max(pad_h));
                // keep the layered window fully on-screen (negative UpdateLayeredWindow origins drop the overlay at screen corners)
                // and draw the shape at the shifted local center so it sits pad_h pixels from the edge.
                let hint_wx = (hint_vx - hs / 2).clamp(0, (screen_w - hs).max(0));
                let hint_wy = (hint_vy - hs / 2).clamp(0, (screen_h - hs).max(0));
                let hint_cx = (hint_vx - hint_wx) as f32;
                let hint_cy = (hint_vy - hint_wy) as f32;
                if hint_pm.is_none() { hint_pm = Some(tiny_skia::Pixmap::new(hs as u32, hs as u32).unwrap()); }
                let pm = hint_pm.as_mut().unwrap();
                pm.fill(tiny_skia::Color::TRANSPARENT);
                if eff_shape == "star" {
                    let now = Instant::now();
                    let sdt = now.duration_since(star_last).as_secs_f32().clamp(0.0, 0.05);
                    star_last = now;
                    let ldown = if hint_demo {
                        let e = (t_start.elapsed().as_millis() as u64) % 8000;
                        e >= 1000 && e < 4000
                    } else {
                        let v = unsafe { GetAsyncKeyState(0x01) };
                        v < 0
                    };
                    if ldown {
                        if !star_down { star_down = true; star_charge = 0.0; star_pulse = 1.0; }
                        star_charge = (star_charge + sdt / 0.75).min(1.0);
                    } else {
                        if star_down { star_down = false; star_pulse = 0.0; }
                        if star_charge > 0.0 { star_charge = (star_charge - sdt / 0.18).max(0.0); }
                        if star_pulse < 1.0 { star_pulse = (star_pulse + sdt / 0.34).min(1.0); }
                    }
                    let dpi_f = if dpi_scale < 1.0 { 1.0 } else { dpi_scale as f32 };
                    draw_hint_star_sk(pm, hint_cx, hint_cy, h_out, h_fill, star_charge, star_pulse, dpi_f);
                } else {
                    let dpi_f = if dpi_scale < 1.0 { 1.0 } else { dpi_scale as f32 };
                    draw_hint_ring_sk(pm, hint_cx, hint_cy, h_out, dpi_f);
                }
                let data = pm.data();
                hint_bgra.clear();
                hint_bgra.reserve((hs as usize) * (hs as usize) * 4);
                for px in data.chunks_exact(4) {
                    hint_bgra.push(px[2]); hint_bgra.push(px[1]); hint_bgra.push(px[0]); hint_bgra.push(px[3]);
                }
                unsafe {
                    if !hint_dib.bits.is_null() && hint_bgra.len() == (hs as usize) * (hs as usize) * 4 {
                        ptr::copy_nonoverlapping(hint_bgra.as_ptr(), hint_dib.bits, hint_bgra.len());
                    }
                    let dst = POINT { x: hint_wx + vs_x, y: hint_wy + vs_y };
                    let size = SIZE { cx: hs, cy: hs };
                    let srcp = POINT { x: 0, y: 0 };
                    let bf = BLENDFUNCTION { blend_op: 0, blend_flags: 0, source_constant_alpha: 255, alpha_format: 1 };
                    UpdateLayeredWindow(hint_hwnd, ptr::null_mut(), &dst, &size, hint_dib.mem_dc, &srcp, 0, &bf, 2);
                    if !hint_shown { ShowWindow(hint_hwnd, 8); hint_shown = true; }
                }
            } else if hint_shown {
                unsafe { ShowWindow(hint_hwnd, 0); }
                hint_shown = false;
            }
            let bgra = raster.to_bgra();
            unsafe {
                if !dib.bits.is_null() && bgra.len() == (tick_w as usize) * (tick_h as usize) * 4 {
                    ptr::copy_nonoverlapping(bgra.as_ptr(), dib.bits, bgra.len());
                }
                let dst = POINT { x: if preview_mode { stage_x + ox } else { vs_x + ox }, y: if preview_mode { stage_y + oy } else { vs_y + oy } };
                let size = SIZE { cx: tick_w, cy: tick_h };
                let srcp = POINT { x: 0, y: 0 };
                let bf = BLENDFUNCTION { blend_op: 0, blend_flags: 0, source_constant_alpha: 255, alpha_format: 1 };
                UpdateLayeredWindow(hwnd, ptr::null_mut(), &dst, &size, dib.mem_dc, &srcp, 0, &bf, 2);
            }
            frames += 1;
            fps_win_frames += 1;
            if let Some(ref dd) = dump_frames_dir {
                if dump_next <= Instant::now() {
                    unsafe {
                        if !dib.bits.is_null() && tick_w > 0 && tick_h > 0 {
                            let len = (tick_w as usize) * (tick_h as usize) * 4;
                            let sl = std::slice::from_raw_parts(dib.bits, len);
                            let _ = fs::write(dd.join(format!("f_{:05}.bgra", dump_idx)), sl);
                        }
                    }
                    if let Ok(mut f) = fs::OpenOptions::new().append(true).open(dd.join("frames.csv")) {
                        let _ = writeln!(f, "{},{},{},{},{}", dump_idx, t_start.elapsed().as_millis(), state, tick_w, tick_h);
                    }
                    dump_idx += 1;
                    dump_next = Instant::now() + Duration::from_millis(dump_interval_ms);
                }
            }

            // toy overlays (up to 4 layered windows: yarn / paper / bird / butterfly)
            if parts.len() >= 12 {
                if menu_open {
                    if !toys_hidden_menu {
                        toys_hidden_menu = true;
                        log.log("menu open -> hide toy overlays");
                    }
                    for ts in toy_slots.iter_mut() {
                        if !ts.hwnd.is_null() && ts.shown {
                            ts.shown = false; ts.front = false;
                            unsafe { ShowWindow(ts.hwnd, 0); }
                        }
                    }
                } else {
                if toys_hidden_menu {
                    toys_hidden_menu = false;
                    log.log("menu closed -> show toy overlays");
                }
                let mut used = [false; 4];
                let mut gi = 0usize;
                for grp in parts[11].split(';') {
                    if gi >= 4 { break; }
                    let tf: Vec<&str> = grp.split(',').collect();
                    if tf.len() < 7 || (tf[0] != "toy" && tf[0] != "yarn") { continue; }
                    let si = gi;
                    gi += 1;
                    let ts = &mut toy_slots[si];
                    if ts.hwnd.is_null() { continue; }
                    let tbx: i32 = tf[1].parse().unwrap_or(0);
                    let tby: i32 = tf[2].parse().unwrap_or(0);
                    let tbw: i32 = tf[3].parse().unwrap_or(0);
                    let tbh: i32 = tf[4].parse().unwrap_or(0);
                    let tfront = tf[5] == "1";
                    let mut nb: usize = tf[6].parse().unwrap_or(0);
                    let off: usize = if tf.len() >= 8 { tf[7].parse().unwrap_or(0) } else { 0 };
                    let tkind = if tf.len() >= 9 { tf[8] } else { "" };
                    // Vector bird/butterfly at 1x with tiny-skia AA stays crisp and cheap; JADE_TOY_SS=1..3 remains a debug override.
                    let want_ss: u32 = if let Ok(v) = std::env::var("JADE_TOY_SS") { v.parse::<u32>().unwrap_or(1).clamp(1, 3) } else { 1 };
                    if nb > 0 && tbw > 0 && tbh > 0 {
                        if tbw != ts.w || tbh != ts.h || ts.raster.ss != want_ss {
                            ts.w = tbw; ts.h = tbh;
                            ts.raster = Raster::new_ss(tbw as u32, tbh as u32, want_ss);
                            ts.dib.free();
                            ts.dib = Dib::new(tbw, tbh).expect("toy dib resize");
                        }
                        if off >= b_cap { nb = 0; } else if off + nb > b_cap { nb = b_cap - off; }
                        if nb > 0 {
                            let bops: &[f32] = unsafe { std::slice::from_raw_parts(b_ptr.add(off), nb) };
                            ts.raster.rasterize(bops);
                            let bbgra = ts.raster.to_bgra();
                            unsafe {
                                if !ts.dib.bits.is_null() && bbgra.len() == (ts.w as usize) * (ts.h as usize) * 4 {
                                    ptr::copy_nonoverlapping(bbgra.as_ptr(), ts.dib.bits, bbgra.len());
                                }
                                let bdst = POINT { x: if preview_mode { stage_x + tbx } else { vs_x + tbx }, y: if preview_mode { stage_y + tby } else { vs_y + tby } };
                                let bsize = SIZE { cx: ts.w, cy: ts.h };
                                let bsrc = POINT { x: 0, y: 0 };
                                let bbf = BLENDFUNCTION { blend_op: 0, blend_flags: 0, source_constant_alpha: 255, alpha_format: 1 };
                                UpdateLayeredWindow(ts.hwnd, ptr::null_mut(), &bdst, &bsize, ts.dib.mem_dc, &bsrc, 0, &bbf, 2);
                            }
                            if !ts.shown { unsafe { ShowWindow(ts.hwnd, 8); } ts.shown = true; }
                            if tfront != ts.front {
                                ts.front = tfront;
                                unsafe {
                                    if tfront { SetWindowPos(ts.hwnd, -1, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); }
                                    else { SetWindowPos(ts.hwnd, hwnd as isize, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); }
                                }
                            }
                            used[si] = true;
                        }
                    }
                }
                for (si, ts) in toy_slots.iter_mut().enumerate() {
                    if !used[si] && ts.shown {
                        ts.shown = false;
                        ts.front = false;
                        unsafe { ShowWindow(ts.hwnd, 0); }
                    }
                }
                }
            }
        }
        // fps calc
        let fw = fps_win_start.elapsed().as_secs_f64();
        if fw >= 1.0 {
            fps = fps_win_frames as f64 / fw;
            fps_win_start = Instant::now();
            fps_win_frames = 0;
        }
        // status
        if status_path.is_some() && last_status.elapsed() >= Duration::from_millis(400) {
            last_status = Instant::now();
            let (ws, _priv) = mem_info();
            let txt = format!(
                "pid={}\nmode={}\nscale={}\nhint={}\nholdsCursor={}\nsuspended={}\nstate={}\nframes={}\nfps={:.1}\nuptimeMs={}\nox={}\noy={}\nwsMB={:.1}\n",
                pid_self, settings.mode, settings.scale_pct, settings.hint, if held { 1 } else { 0 }, if suspended { 1 } else { 0 }, state, frames, fps, t_start.elapsed().as_millis(), ox, oy, ws
            );
            if let Some(ref sp) = status_path {
                let tmp = sp.with_extension("tmp");
                if fs::write(&tmp, &txt).is_ok() { let _ = fs::rename(&tmp, sp); }
            }
        }
        // engine events log (occasionally)
        if last_events_poll.elapsed() >= Duration::from_millis(1000) {
            last_events_poll = Instant::now();
            let k = v8::String::new(scope, "events").unwrap();
            if let Some(v) = rt_obj.get(scope, k.into()) {
                let fres: Result<v8::Local<v8::Function>, _> = v.try_into();
                if let Ok(f) = fres {
                    if let Some(ev) = f.call(scope, recv_val, &[]) {
                        let s = ev.to_rust_string_lossy(scope);
                        if !s.is_empty() { log.log(&format!("engine events: {}", s)); }
                    }
                }
            }
        }
    }

    // optional debug frame dump (BGRA premultiplied) before freeing DIBs
    if let Some(ref dd) = dump_dir {
        let _ = fs::create_dir_all(dd);
        unsafe {
            if !dib.bits.is_null() && tick_w > 0 && tick_h > 0 {
                let len = (tick_w as usize) * (tick_h as usize) * 4;
                let sl = std::slice::from_raw_parts(dib.bits, len);
                let _ = fs::write(dd.join("cat.bgra"), sl);
                let _ = fs::write(dd.join("cat.txt"), format!("{} {}", tick_w, tick_h));
            }
            for (bi, ts) in toy_slots.iter().enumerate() {
                if !ts.dib.bits.is_null() && ts.w > 0 && ts.h > 0 {
                    let len = (ts.w as usize) * (ts.h as usize) * 4;
                    let sl = std::slice::from_raw_parts(ts.dib.bits, len);
                    let bn = if bi == 0 { "ball".to_string() } else { format!("ball{}", bi + 1) };
                    let _ = fs::write(dd.join(format!("{}.bgra", bn)), sl);
                    let _ = fs::write(dd.join(format!("{}.txt", bn)), format!("{} {}", ts.w, ts.h));
                }
            }
        }
        log.log("frame dump written");
    }
    for ts in toy_slots.iter() { ts.dib.free(); }
    // cleanup
    if held { restore_all(&log); }
    unsafe {
        if !hook.is_null() { UnhookWindowsHookEx(hook); }
    }
    dib.free();
    let (ws, privm) = mem_info();
    log.log(&format!("exit frames={} uptimeMs={} wsMB={:.1} privMB={:.1}", frames, t_start.elapsed().as_millis(), ws, privm));
    drop(scope);
    let _ = handle_scope;
}
