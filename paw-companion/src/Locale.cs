using System;
using System.Globalization;

sealed class Locale
{
    public static readonly string[] NativeNames = { "简体中文", "繁體中文", "English", "日本語", "한국어" };

    public string TrayText;
    public string StudioTitle, StageTitle, HotkeyHint;
    public string TabLook, TabCursor, TabActions, TabSettings;
    public string CoatSection, RandomCoat, SizeSection, VolumeSection, YarnLabel, CaptureHideLabel, LanguageSection;
    public string CursorSection, CursorSafeNote, CursorImport, LaserTrailLabel, ToyReactionLabel, CursorDialogTitle;
    public string Pause, Resume, Quit, Mute, Timeout, RunningNote, PausedNote;
    public string[] Coats, Cursors, Sizes, StudioActions, QuickChips;

    static readonly Locale[] All =
    {
        // 0: Simplified Chinese (zh-CN)
        new Locale
        {
            TrayText = "PawCursor · Alt+P 或单击打开面板，双击退出",
            StudioTitle = "PawCursor Studio",
            StageTitle = "实时互动舞台",
            HotkeyHint = "按 Alt+P 随时打开/隐藏面板；关闭窗口仅隐藏，小猫继续在桌面陪伴。",
            TabLook = "外观花色",
            TabCursor = "鼠标指针",
            TabActions = "动作预览",
            TabSettings = "音效设置",
            CoatSection = "选择花色",
            RandomCoat = "随机换一只",
            SizeSection = "猫咪体型",
            CursorSection = "逗猫鼠标指针",
            CursorSafeNote = "退出自动恢复默认",
            CursorImport = "导入图片…",
            LaserTrailLabel = "激光红点尾迹",
            ToyReactionLabel = "猫咪玩具联动",
            CursorDialogTitle = "选择自定义鼠标指针 (.cur / .ico / .png)",
            VolumeSection = "音效音量",
            YarnLabel = "拖动鼠标时显示毛线球",
            CaptureHideLabel = "截图 / 录屏 / 投屏时隐藏小猫",
            LanguageSection = "界面语言",
            Pause = "暂停跟随",
            Resume = "继续跟随",
            Quit = "退出 PawCursor",
            Mute = "静音",
            Timeout = "启动超时",
            RunningNote = "正在桌面陪伴中",
            PausedNote = "已暂停桌面跟随",
            Coats = new[] { "黑猫", "橘猫", "白猫·灰心", "三花", "美短银虎", "狸花", "暹罗猫", "奶牛猫", "布偶猫", "英短蓝猫", "金渐层", "银渐层" },
            Cursors = new[] { "系统默认", "激光红点", "小鱼干", "毛线球", "逗猫羽毛", "小老鼠", "自定义指针" },
            Sizes = new[] { "小号", "中号", "大号" },
            StudioActions = new[] { "洗脸", "踩奶", "飞扑跳跃", "喵一声", "左爪拍击", "右爪拍击", "双爪拍击", "团身翻滚", "开心转圈", "转晕跌倒", "睡觉打盹", "伸懒腰醒来" },
            QuickChips = new[] { "洗脸", "踩奶", "三连拍" }
        },
        // 1: Traditional Chinese (zh-TW)
        new Locale
        {
            TrayText = "PawCursor · Alt+P 或單擊打開面板，雙擊退出",
            StudioTitle = "PawCursor Studio",
            StageTitle = "即時互動舞台",
            HotkeyHint = "按 Alt+P 隨時打開/隱藏面板；關閉視窗僅隱藏，小貓繼續陪伴桌面。",
            TabLook = "外觀花色",
            TabCursor = "滑鼠指標",
            TabActions = "動作預覽",
            TabSettings = "音效設定",
            CoatSection = "選擇花色",
            RandomCoat = "隨機換一隻",
            SizeSection = "貓咪體型",
            CursorSection = "逗貓滑鼠指標",
            CursorSafeNote = "退出自動還原預設",
            CursorImport = "匯入圖片…",
            LaserTrailLabel = "雷射紅點尾跡",
            ToyReactionLabel = "貓咪玩具聯動",
            CursorDialogTitle = "選擇自訂滑鼠指標 (.cur / .ico / .png)",
            VolumeSection = "音效音量",
            YarnLabel = "拖動滑鼠時顯示毛線球",
            CaptureHideLabel = "截圖 / 錄影 / 投屏時隱藏小貓",
            LanguageSection = "介面語言",
            Pause = "暫停跟隨",
            Resume = "繼續跟隨",
            Quit = "退出 PawCursor",
            Mute = "靜音",
            Timeout = "啟動逾時",
            RunningNote = "正在桌面陪伴中",
            PausedNote = "已暫停桌面跟隨",
            Coats = new[] { "黑貓", "橘貓", "白貓·灰心", "三花", "美短銀虎", "狸花", "暹羅貓", "乳牛貓", "布偶貓", "英短藍貓", "金漸層", "銀漸層" },
            Cursors = new[] { "系統預設", "雷射紅點", "小魚乾", "毛線球", "逗貓羽毛", "小老鼠", "自訂指標" },
            Sizes = new[] { "小號", "中號", "大號" },
            StudioActions = new[] { "洗臉", "踩奶", "飛撲跳躍", "喵一聲", "左爪拍擊", "右爪拍擊", "雙爪拍擊", "團身翻滾", "開心轉圈", "轉暈跌倒", "睡覺打盹", "伸懶腰醒來" },
            QuickChips = new[] { "洗臉", "踩奶", "三連拍" }
        },
        // 2: English (en)
        new Locale
        {
            TrayText = "PawCursor · Alt+P or click studio, double-click quit",
            StudioTitle = "PawCursor Studio",
            StageTitle = "Live Stage",
            HotkeyHint = "Press Alt+P anytime to toggle this window. Closing hides it while your kitten stays active.",
            TabLook = "Coats",
            TabCursor = "Cursor",
            TabActions = "Actions",
            TabSettings = "Settings",
            CoatSection = "Choose Coat",
            RandomCoat = "Surprise Me",
            SizeSection = "Kitten Size",
            CursorSection = "Toy Pointer",
            CursorSafeNote = "Auto-restores on exit",
            CursorImport = "Import…",
            LaserTrailLabel = "Laser Trail",
            ToyReactionLabel = "Cat Toy React",
            CursorDialogTitle = "Choose Custom Cursor (.cur / .ico / .png)",
            VolumeSection = "Sound Volume",
            YarnLabel = "Show yarn ball when dragging",
            CaptureHideLabel = "Hide from screenshots & recording",
            LanguageSection = "Interface Language",
            Pause = "Pause",
            Resume = "Resume",
            Quit = "Quit PawCursor",
            Mute = "Mute",
            Timeout = "Startup timed out",
            RunningNote = "Active on desktop",
            PausedNote = "Paused on desktop",
            Coats = new[] { "Black Cat", "Orange", "White Heart", "Calico", "Silver Tabby", "Mackerel", "Siamese", "Tuxedo", "Ragdoll", "British Blue", "Golden", "Silver Mist" },
            Cursors = new[] { "System Default", "Laser Dot", "Dried Fish", "Yarn Ball", "Feather Toy", "Toy Mouse", "Custom Image" },
            Sizes = new[] { "Small", "Medium", "Large" },
            StudioActions = new[] { "Wash Face", "Knead", "Pounce Leap", "Meow", "Left Swat", "Right Swat", "Both Swat", "Roll Over", "Happy Spin", "Dizzy Fall", "Take a Nap", "Stretch Wake" },
            QuickChips = new[] { "Wash", "Knead", "3 Swats" }
        },
        // 3: Japanese (ja)
        new Locale
        {
            TrayText = "PawCursor · Alt+P/クリックで設定、ダブルクリック終了",
            StudioTitle = "PawCursor Studio",
            StageTitle = "ライブステージ",
            HotkeyHint = "Alt+P でいつでも開閉できます。閉じても子猫はデスクトップに残ります。",
            TabLook = "毛色",
            TabCursor = "ポインタ",
            TabActions = "アクション",
            TabSettings = "設定",
            CoatSection = "毛色を選ぶ",
            RandomCoat = "ランダム",
            SizeSection = "サイズ",
            CursorSection = "おもちゃポインタ",
            CursorSafeNote = "終了時に自動復元",
            CursorImport = "画像を選択…",
            LaserTrailLabel = "レーザー軌跡",
            ToyReactionLabel = "猫の反応連動",
            CursorDialogTitle = "カスタムポインタを選択 (.cur / .ico / .png)",
            VolumeSection = "効果音の音量",
            YarnLabel = "ドラッグ時に毛糸玉を表示",
            CaptureHideLabel = "スクショ・録画・画面共有に映らない",
            LanguageSection = "表示言語",
            Pause = "一時停止",
            Resume = "再開",
            Quit = "終了する",
            Mute = "ミュート",
            Timeout = "起動がタイムアウトしました",
            RunningNote = "デスクトップで稼働中",
            PausedNote = "一時停止中",
            Coats = new[] { "黒猫", "茶トラ", "白猫ハート", "三毛猫", "アメショ", "キジトラ", "シャム猫", "ハチワレ", "ラグドール", "ブリブルー", "金シェード", "銀シェード" },
            Cursors = new[] { "システム標準", "レーザー赤点", "煮干し", "毛糸玉", "猫じゃらし", "ネズミ玩具", "カスタム画像" },
            Sizes = new[] { "小", "中", "大" },
            StudioActions = new[] { "顔洗い", "ふみふみ", "飛びつき", "にゃー", "左パンチ", "右パンチ", "両手パンチ", "ごろりん", "ハッピー回転", "めまい転び", "おやすみ", "のび〜起床" },
            QuickChips = new[] { "顔洗い", "ふみ", "3連打" }
        },
        // 4: Korean (ko)
        new Locale
        {
            TrayText = "PawCursor · Alt+P 또는 클릭 패널, 더블클릭 종료",
            StudioTitle = "PawCursor Studio",
            StageTitle = "실시간 무대",
            HotkeyHint = "Alt+P 로 언제든 패널을 열 수 있습니다. 창을 닫아도 고양이는 계속 함께합니다.",
            TabLook = "털색",
            TabCursor = "커서",
            TabActions = "동작",
            TabSettings = "설정",
            CoatSection = "털 색상 선택",
            RandomCoat = "랜덤 뽑기",
            SizeSection = "고양이 크기",
            CursorSection = "장난감 커서",
            CursorSafeNote = "종료 시 자동 복원",
            CursorImport = "이미지 불러오기…",
            LaserTrailLabel = "레이저 잔상",
            ToyReactionLabel = "고양이 반응 연동",
            CursorDialogTitle = "사용자 지정 커서 선택 (.cur / .ico / .png)",
            VolumeSection = "효과음 음량",
            YarnLabel = "드래그 시 실타래 표시",
            CaptureHideLabel = "스크린샷 · 녹화 · 화면 공유에서 숨기기",
            LanguageSection = "인터페이스 언어",
            Pause = "일시정지",
            Resume = "다시 시작",
            Quit = "PawCursor 종료",
            Mute = "음소거",
            Timeout = "시작 시간 초과",
            RunningNote = "바탕화면에서 활동 중",
            PausedNote = "일시정지됨",
            Coats = new[] { "검은 냥이", "치즈 태비", "하트 백냥", "삼색 냥이", "실버 태비", "고등어냥", "샴 고양이", "턱시도냥", "랙돌", "블루 숏헤어", "골드 셰이드", "실버 셰이드" },
            Cursors = new[] { "시스템 기본", "레이저 포인트", "말린 생선", "털실 공", "깃털 낚시대", "장난감 쥐", "사용자 이미지" },
            Sizes = new[] { "작게", "보통", "크게" },
            StudioActions = new[] { "세수하기", "꾹꾹이", "점프 덮치기", "야옹", "왼발 펀치", "오른발 펀치", "양발 펀치", "구르기", "신난 회전", "어질 꽈당", "낮잠 자기", "기지개 기상" },
            QuickChips = new[] { "세수", "꾹꾹이", "3연타" }
        }
    };

    public static int Count { get { return All.Length; } }

    public static Locale Get(int id)
    {
        return All[id >= 0 && id < All.Length ? id : 0];
    }

    public static int Detect()
    {
        CultureInfo ui = CultureInfo.CurrentUICulture;
        string name = ui.Name;
        string two = ui.TwoLetterISOLanguageName;
        if (String.Equals(two, "zh", StringComparison.OrdinalIgnoreCase))
        {
            if (name.IndexOf("Hant", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("TW", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("HK", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("MO", StringComparison.OrdinalIgnoreCase) >= 0)
                return 1;
            return 0;
        }
        if (String.Equals(two, "ja", StringComparison.OrdinalIgnoreCase)) return 3;
        if (String.Equals(two, "ko", StringComparison.OrdinalIgnoreCase)) return 4;
        return 2;
    }

    public static void VerifyAll(int coatCount, int actionCount)
    {
        for (int i = 0; i < All.Length; i++)
        {
            Locale loc = All[i];
            if (String.IsNullOrEmpty(loc.TrayText) || loc.TrayText.Length > 63)
                throw new InvalidOperationException("Invalid tray text for locale " + i);
            if (loc.Coats == null || loc.Coats.Length != coatCount)
                throw new InvalidOperationException("Coat label mismatch for locale " + i);
            if (loc.Cursors == null || loc.Cursors.Length != CursorToys.Count)
                throw new InvalidOperationException("Cursor label mismatch for locale " + i);
            if (loc.StudioActions == null || loc.StudioActions.Length != actionCount)
                throw new InvalidOperationException("Studio action mismatch for locale " + i);
            if (loc.Sizes == null || loc.Sizes.Length != 3)
                throw new InvalidOperationException("Size label mismatch for locale " + i);
        }
    }
}
