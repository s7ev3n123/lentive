#![windows_subsystem = "windows"]
use std::{
    fs,
    io::{BufRead, BufReader, Write},
    mem::{size_of, zeroed},
    path::PathBuf,
    process::{Command, Stdio},
    ptr::null_mut,
};
use windows::{
    core::HSTRING, Globalization::Language, Graphics::Imaging::*, Media::Ocr::OcrEngine,
    Storage::Streams::DataWriter,
};
use windows_sys::Win32::{
    Foundation::*,
    Graphics::Gdi::*,
    UI::{HiDpi::*, Input::KeyboardAndMouse::*, Shell::*, WindowsAndMessaging::*},
};
type Res<T> = Result<T, Box<dyn std::error::Error>>;
fn wide(s: &str) -> Vec<u16> {
    s.encode_utf16().chain([0]).collect()
}
fn alert(s: &str) {
    unsafe {
        MessageBoxW(
            null_mut(),
            wide(s).as_ptr(),
            wide("Lentive").as_ptr(),
            MB_TOPMOST,
        );
    }
}
fn ui() -> Command {
    Command::new(
        std::env::current_exe()
            .unwrap()
            .with_file_name("Lentive.Editor.exe"),
    )
}
fn config() -> PathBuf {
    PathBuf::from(std::env::var_os("LOCALAPPDATA").unwrap()).join("Lentive/settings.txt")
}
fn settings() -> Vec<String> {
    let mut a = vec!["0", "44", "2", "44", "", "", "ru"]
        .into_iter()
        .map(String::from)
        .collect::<Vec<_>>();
    for (i, s) in fs::read_to_string(config())
        .unwrap_or_default()
        .lines()
        .take(7)
        .enumerate()
    {
        a[i] = s.to_owned();
    }
    a
}
fn recognize(p: &[u8], w: i32, h: i32, lang: &str) -> Res<String> {
    let d = DataWriter::new()?;
    d.WriteBytes(p)?;
    let b =
        SoftwareBitmap::CreateCopyFromBuffer(&d.DetachBuffer()?, BitmapPixelFormat::Bgra8, w, h)?;
    let e = OcrEngine::TryCreateFromLanguage(&Language::CreateLanguage(&HSTRING::from(lang))?)
        .or_else(|_| OcrEngine::TryCreateFromUserProfileLanguages())?;
    let lines = e.RecognizeAsync(&b)?.join()?.Lines()?;
    let mut out = vec![];
    for i in 0..lines.Size()? {
        out.push(lines.GetAt(i)?.Text()?.to_string());
    }
    Ok(out.join("\r\n"))
}
unsafe extern "system" fn monitor(m: HMONITOR, _: HDC, _: *mut RECT, data: LPARAM) -> BOOL {
    let (name, r) = &mut *(data as *mut (String, Option<RECT>));
    let mut info: MONITORINFOEXW = zeroed();
    info.monitorInfo.cbSize = size_of::<MONITORINFOEXW>() as _;
    if GetMonitorInfoW(m, &mut info.monitorInfo) != 0
        && (String::from_utf16_lossy(&info.szDevice).trim_end_matches('\0') == name
            || (name.is_empty() && info.monitorInfo.dwFlags & 1 != 0))
    {
        *r = Some(info.monitorInfo.rcMonitor);
    }
    1
}
unsafe fn grab(x: i32, y: i32, w: i32, h: i32) -> Res<Vec<u8>> {
    let dc = GetDC(null_mut());
    let mem = CreateCompatibleDC(dc);
    let mut info: BITMAPINFO = zeroed();
    let hd = &mut info.bmiHeader;
    hd.biSize = size_of::<BITMAPINFOHEADER>() as _;
    hd.biWidth = w;
    hd.biHeight = -h;
    hd.biPlanes = 1;
    hd.biBitCount = 32;
    let mut bits = null_mut();
    let bmp = CreateDIBSection(dc, &info, DIB_RGB_COLORS, &mut bits, null_mut(), 0);
    let old = SelectObject(mem, bmp);
    let ok = !bits.is_null() && BitBlt(mem, 0, 0, w, h, dc, x, y, SRCCOPY | CAPTUREBLT) != 0;
    GdiFlush();
    let result = if ok {
        Ok(std::slice::from_raw_parts(bits as *const u8, w as usize * h as usize * 4).to_vec())
    } else {
        Err("Не удалось снять экран".into())
    };
    SelectObject(mem, old);
    DeleteObject(bmp);
    DeleteDC(mem);
    ReleaseDC(null_mut(), dc);
    result
}
fn capture(quick: bool) -> Res<()> {
    let a = settings();
    let (x, y, w, h) = unsafe {
        if quick {
            let mut pair: (String, Option<RECT>) = (a[4].clone(), None);
            EnumDisplayMonitors(
                null_mut(),
                std::ptr::null(),
                Some(monitor),
                &mut pair as *mut _ as _,
            );
            let r = pair
                .1
                .ok_or("Выбранный монитор отключён. Откройте настройки.")?;
            (r.left, r.top, r.right - r.left, r.bottom - r.top)
        } else {
            (
                GetSystemMetrics(76),
                GetSystemMetrics(77),
                GetSystemMetrics(78),
                GetSystemMetrics(79),
            )
        }
    };
    let mut p = unsafe { grab(x, y, w, h)? };
    if quick {
        let dir = if a[5].is_empty() {
            PathBuf::from(std::env::var_os("USERPROFILE").unwrap()).join("Pictures/Lentive")
        } else {
            PathBuf::from(&a[5])
        };
        fs::create_dir_all(&dir)?;
        let path = dir.join(format!(
            "Lentive-{}.png",
            std::time::SystemTime::now()
                .duration_since(std::time::UNIX_EPOCH)?
                .as_millis()
        ));
        for c in p.chunks_exact_mut(4) {
            c.swap(0, 2);
            c[3] = 255;
        }
        let mut enc = png::Encoder::new(
            std::io::BufWriter::new(fs::File::create_new(path)?),
            w as _,
            h as _,
        );
        enc.set_color(png::ColorType::Rgba);
        let mut writer = enc.write_header()?;
        writer.write_image_data(&p)?;
        writer.finish()?;
    } else {
        let mut child = ui()
            .args([x, y, w, h].map(|v| v.to_string()))
            .stdin(Stdio::piped())
            .stdout(Stdio::piped())
            .spawn()?;
        let mut pipe = child.stdin.take().unwrap();
        pipe.write_all(&p)?;
        drop(p);
        let mut reader = BufReader::new(child.stdout.take().unwrap());
        use std::io::Read;
        loop {
            let mut header = String::new();
            if reader.read_line(&mut header)? == 0 {
                break;
            }
            let dims = header
                .split_whitespace()
                .map(str::parse::<i32>)
                .collect::<Result<Vec<_>, _>>()?;
            if dims.len() != 2 || dims.iter().any(|v| !(1..=4096).contains(v)) {
                break;
            }
            let mut data = vec![0; (dims[0] * dims[1] * 4) as usize];
            reader.read_exact(&mut data)?;
            let text = recognize(&data, dims[0], dims[1], &settings()[6])
                .unwrap_or_else(|e| format!("!ERROR!{e}"));
            pipe.write_all(&(text.len() as i32).to_le_bytes())?;
            pipe.write_all(text.as_bytes())?;
            pipe.flush()?;
        }
        if !child.wait()?.success() {
            return Err("Редактор завершился с ошибкой".into());
        }
    }
    Ok(())
}

unsafe fn keys() {
    let a = settings();
    for i in [0, 1] {
        UnregisterHotKey(null_mut(), i + 1);
        if RegisterHotKey(
            null_mut(),
            i + 1,
            a[2 * i as usize].parse::<u32>().unwrap_or(0) | MOD_NOREPEAT,
            a[2 * i as usize + 1].parse().unwrap_or(44),
        ) == 0
        {
            alert(&format!("Клавиша для действия «{}» занята. Выберите другую комбинацию или отключите открытие «Ножниц» по Print Screen в параметрах клавиатуры Windows.",["Область","Быстрый снимок"][i as usize]));
        }
    }
}
fn main() {
    unsafe {
        let file = config();
        if !file.exists() {
            let old =
                PathBuf::from(std::env::var_os("LOCALAPPDATA").unwrap()).join("Linza/settings.txt");
            if old.is_file() {
                let _ = fs::create_dir_all(file.parent().unwrap());
                let _ = fs::copy(old, file);
            }
        }
        SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        let _ = windows::Win32::System::WinRT::RoInitialize(
            windows::Win32::System::WinRT::RO_INIT_MULTITHREADED,
        );
        if std::env::args().nth(1).as_deref() == Some("--region") {
            if let Err(e) = capture(false) {
                if let Some(io) = e.downcast_ref::<std::io::Error>() {
                    if matches!(
                        io.kind(),
                        std::io::ErrorKind::BrokenPipe | std::io::ErrorKind::UnexpectedEof
                    ) {
                        return;
                    }
                }
                alert(&e.to_string());
            }
            return;
        }
        let class = wide("STATIC");
        let name = wide("Lentive_Tray_37291");
        let old = FindWindowW(class.as_ptr(), name.as_ptr());
        if !old.is_null() {
            return;
        }
        let hwnd = CreateWindowExW(
            0,
            class.as_ptr(),
            name.as_ptr(),
            0,
            0,
            0,
            0,
            0,
            null_mut(),
            null_mut(),
            null_mut(),
            null_mut(),
        );
        let mut n: NOTIFYICONDATAW = zeroed();
        n.cbSize = size_of::<NOTIFYICONDATAW>() as _;
        n.hWnd = hwnd;
        n.uID = 1;
        n.uFlags = NIF_ICON | NIF_TIP | NIF_MESSAGE;
        n.uCallbackMessage = WM_APP;
        n.hIcon = LoadImageW(
            windows_sys::Win32::System::LibraryLoader::GetModuleHandleW(std::ptr::null()),
            1usize as _,
            IMAGE_ICON,
            GetSystemMetrics(SM_CXSMICON),
            GetSystemMetrics(SM_CYSMICON),
            LR_SHARED,
        );
        let tip = wide("Lentive · Настройки");
        n.szTip[..tip.len()].copy_from_slice(&tip);
        Shell_NotifyIconW(NIM_ADD, &n);
        keys();
        let restart = RegisterWindowMessageW(wide("TaskbarCreated").as_ptr());
        let mut busy = false;
        let mut update_ready = false;
        let mut relaunch = false;
        // A short-lived worker handles HTTPS only when the daily check is due.
        SetTimer(hwnd, 71, 12_000, None);
        let mut msg: MSG = zeroed();
        while GetMessageW(&mut msg, null_mut(), 0, 0) > 0 {
            if msg.message == restart {
                Shell_NotifyIconW(NIM_ADD, &n);
                continue;
            }

            if msg.message == WM_TIMER && msg.wParam == 71 {
                SetTimer(hwnd, 71, 3600_000, None);
                let path = config();
                let enabled = fs::read_to_string(&path)
                    .unwrap_or_default()
                    .lines()
                    .nth(12)
                    != Some("0");
                let due = fs::metadata(path.with_file_name("last-check.txt"))
                    .and_then(|m| m.modified())
                    .ok()
                    .and_then(|time| time.elapsed().ok())
                    .map_or(true, |age| age.as_secs() >= 86400);
                if enabled && due {
                    let handle = hwnd as usize;
                    std::thread::spawn(move || {
                        if ui().arg("--check").status().ok().and_then(|s| s.code()) == Some(42) {
                            PostMessageW(handle as _, WM_APP + 3, 0, 0);
                        }
                    });
                }
                continue;
            }
            if msg.message == WM_APP + 3 {
                update_ready = true;
                let mut balloon = n;
                balloon.uFlags = NIF_INFO;
                balloon.dwInfoFlags = NIIF_INFO | NIIF_RESPECT_QUIET_TIME;
                let t = wide("Обновление Lentive");
                let body =
                    wide("Доступна новая версия. Нажмите, чтобы посмотреть изменения и обновить.");
                balloon.szInfoTitle[..t.len()].copy_from_slice(&t);
                balloon.szInfo[..body.len()].copy_from_slice(&body);
                Shell_NotifyIconW(NIM_MODIFY, &balloon);
                continue;
            }
            let mut action = 0;

            if msg.message == WM_APP + 2 {
                if msg.wParam == 1 {
                    for i in 1..=2 {
                        UnregisterHotKey(null_mut(), i);
                    }
                    keys();
                }
                busy = false;
                continue;
            }
            if msg.message == WM_APP
                && (msg.lParam as u32 == WM_LBUTTONUP
                    || msg.lParam as u32 == WM_RBUTTONUP
                    || msg.lParam as u32 == NIN_BALLOONUSERCLICK)
            {
                if busy {
                    continue;
                }
                busy = true;
                for i in 1..=2 {
                    UnregisterHotKey(null_mut(), i);
                }
                let handle = hwnd as usize;
                let updates = update_ready || msg.lParam as u32 == NIN_BALLOONUSERCLICK;
                update_ready = false;
                std::thread::spawn(move || {
                    let mut window = ui();
                    if updates {
                        window.arg("--updates");
                    }
                    let code = match window.status() {
                        Ok(s) => s.code().unwrap_or(0),
                        Err(e) => {
                            alert(&e.to_string());
                            3
                        }
                    };
                    PostMessageW(handle as _, WM_APP + 1, code as _, 0);
                });
                continue;
            } else if msg.message == WM_APP + 1 {
                busy = false;
                action = msg.wParam as i32;
                if action == 43 {
                    relaunch = true;
                    break;
                }
                if action == 3 {
                    break;
                }
                keys();
                if action > 0 {
                    std::thread::sleep(std::time::Duration::from_millis(250));
                }
            } else if msg.message == WM_HOTKEY {
                action = msg.wParam as i32;
            } else {
                TranslateMessage(&msg);
                DispatchMessageW(&msg);
            }

            if !busy && (action == 1 || action == 2) {
                busy = true;
                let handle = hwnd as usize;
                std::thread::spawn(move || {
                    if action == 1 {
                        if let Err(e) = Command::new(std::env::current_exe().unwrap())
                            .arg("--region")
                            .status()
                        {
                            alert(&e.to_string());
                        }
                    } else if let Err(e) = capture(true) {
                        alert(&e.to_string());
                    }
                    PostMessageW(handle as _, WM_APP + 2, action as _, 0);
                });
            }
        }
        Shell_NotifyIconW(NIM_DELETE, &n);
        KillTimer(hwnd, 71);
        DestroyWindow(hwnd);
        if relaunch {
            let path = std::env::current_exe()
                .unwrap()
                .with_file_name("Lentive.exe");
            if let Err(e) = Command::new(path).spawn() {
                alert(&format!(
                    "Не удалось перезапустить Lentive. Запустите Lentive.exe вручную. {}",
                    e
                ));
            }
        }
    }
}
