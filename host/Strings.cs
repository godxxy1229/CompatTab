using System;
using System.Globalization;

namespace CompatTab
{
    // User-visible text of the Windows viewer. Codes match the extension's _locales folders.
    internal static class Strings
    {
        internal static readonly string[] Codes = {"en","ko","ja","zh_CN","zh_TW"};
        internal static readonly string[] Names = {"English","한국어","日本語","简体中文","繁體中文"};
        static int current = Find(CultureInfo.CurrentUICulture.Name);

        internal static int Index { get { return current; } }

        // Accepts zh_CN or zh-CN forms. An empty value selects the Windows display language.
        internal static void SetLanguage(string locale)
        {
            current = Find(String.IsNullOrEmpty(locale) ? CultureInfo.CurrentUICulture.Name : locale);
        }

        static int Find(string locale)
        {
            string[] part = locale.Trim().Replace('_','-').ToLowerInvariant().Split('-');
            switch (part[0])
            {
                case "ko": return 1;
                case "ja": return 2;
                case "zh":
                    if (Array.IndexOf(part,"hans")>0) return 3;
                    return Array.IndexOf(part,"hant")>0 || Array.IndexOf(part,"tw")>0 ||
                        Array.IndexOf(part,"hk")>0 || Array.IndexOf(part,"mo")>0 ? 4 : 3;
                default: return 0;
            }
        }

        static string Pick(params string[] text) { return text[current]; }

        internal static string Error { get { return Pick(
            "The IE viewer could not be opened. Check the Internet Explorer components in Windows.",
            "IE 뷰어를 열 수 없습니다. Windows의 IE 구성 요소를 확인하세요.",
            "IE ビューアーを開けません。Windows の IE コンポーネントを確認してください。",
            "无法打开 IE 查看器。请检查 Windows 的 IE 组件。",
            "無法開啟 IE 檢視器。請檢查 Windows 的 IE 元件。"); } }

        // Standalone launcher
        internal static string Address { get { return Pick(
            "Website &address (HTTP or HTTPS)", "웹사이트 주소(&A)  (HTTP 또는 HTTPS)",
            "Web サイトのアドレス(&A) (HTTP または HTTPS)", "网站地址(&A)（HTTP 或 HTTPS）",
            "網站網址(&A)（HTTP 或 HTTPS）"); } }
        internal static string Open { get { return Pick(
            "&Open with IE", "IE로 열기(&O)", "IE で開く(&O)", "用 IE 打开(&O)", "用 IE 開啟(&O)"); } }
        // Keep the English word so the selector can be found from any language.
        internal static string Language { get { return Pick(
            "&Language", "언어(&L) / Language", "言語(&L) / Language", "语言(&L) / Language", "語言(&L) / Language"); } }
        internal static string Profile { get { return Pick(
            "Compatibility &mode", "호환 모드(&M)", "互換モード(&M)", "兼容模式(&M)", "相容模式(&M)"); } }
        internal static string DefaultMode { get { return Pick(
            "Default", "기본값", "既定", "默认", "預設"); } }
        internal static string JavaCheck { get { return Pick(
            "Check Java", "Java 확인", "Java を確認", "检查 Java", "檢查 Java"); } }
        internal static string JavaMissing { get { return Pick(
            "Java plug-in missing", "Java 플러그인 없음", "Java プラグインなし", "缺少 Java 插件", "缺少 Java 外掛程式"); } }
        internal static string JavaHint { get { return Pick(
            "This page may need the 32-bit Java 8 browser plug-in. Check with the site provider.",
            "32비트 Java 8 브라우저 플러그인이 필요할 수 있습니다. 사이트 운영자에게 문의하세요.",
            "32 ビット版 Java 8 ブラウザープラグインが必要な場合があります。サイト管理者にご確認ください。",
            "此页面可能需要 32 位 Java 8 浏览器插件。请联系网站管理员。",
            "此頁面可能需要 32 位元 Java 8 瀏覽器外掛程式。請洽網站管理員。"); } }
        internal static string Trust { get { return Pick(
            "ActiveX controls may run. Only open sites you trust.",
            "ActiveX가 실행될 수 있습니다. 신뢰하는 사이트만 여세요.",
            "ActiveX が実行される場合があります。信頼できるサイトだけを開いてください。",
            "可能会运行 ActiveX 控件。请仅打开您信任的网站。",
            "可能會執行 ActiveX 控制項。請只開啟您信任的網站。"); } }
        internal static string EmptyAddress { get { return Pick(
            "Enter a website address.", "웹사이트 주소를 입력하세요.", "Web サイトのアドレスを入力してください。",
            "请输入网站地址。", "請輸入網站網址。"); } }
        internal static string AddressError { get { return Pick(
            "Address error", "주소 오류", "アドレス エラー", "地址错误", "網址錯誤"); } }
        internal static string AddressTooLong { get { return Pick(
            "This address is too long. Enter a shorter one.",
            "주소가 너무 깁니다. 더 짧은 주소를 입력하세요.",
            "アドレスが長すぎます。短いアドレスを入力してください。",
            "网址过长。请输入较短的网址。",
            "網址過長。請輸入較短的網址。"); } }
        internal static string BadAddress { get { return Pick(
            "Check the address. Enter any user name and password on the page itself.",
            "주소를 확인하세요. 아이디와 암호는 페이지에서 입력하세요.",
            "アドレスを確認してください。ユーザー名とパスワードはページ上で入力してください。",
            "请检查地址。用户名和密码请在网页中输入。",
            "請檢查網址。使用者名稱和密碼請在網頁中輸入。"); } }

        // Detached window
        internal static string Back { get { return Pick("Back","뒤로","戻る","后退","上一頁"); } }
        internal static string Forward { get { return Pick("Forward","앞으로","進む","前进","下一頁"); } }
        internal static string Fullscreen { get { return Pick(
            "Full screen (F11)","전체 화면 (F11)","全画面 (F11)","全屏 (F11)","全螢幕 (F11)"); } }
        internal static string ExitFullscreen { get { return Pick(
            "Exit full screen (Esc)","전체 화면 종료 (Esc)","全画面を終了 (Esc)","退出全屏 (Esc)","結束全螢幕 (Esc)"); } }
        internal static string Reload { get { return Pick(
            "Starting address (F5)","처음 주소 (F5)","最初のアドレス (F5)","初始地址 (F5)","起始網址 (F5)"); } }
        internal static string NewSession { get { return Pick(
            "Close this viewer and open the original site again.",
            "뷰어를 닫고 처음 사이트를 다시 여세요.",
            "ビューアーを閉じて、最初のサイトをもう一度開いてください。",
            "请关闭查看器并重新打开最初的网站。",
            "請關閉檢視器並重新開啟最初的網站。"); } }
        internal static string RetryHome { get { return Pick(
            "Use the toolbar to reopen the starting address.",
            "도구 모음에서 처음 주소를 다시 여세요.",
            "ツールバーから最初のアドレスを開き直してください。",
            "请在工具栏中重新打开初始地址。",
            "請從工具列重新開啟起始網址。"); } }
        internal static string PopupsOff { get { return Pick(
            "Pop-ups blocked","팝업 차단","ポップアップをブロック中","弹出窗口：阻止","快顯視窗：封鎖"); } }
        internal static string PopupsOn { get { return Pick(
            "Pop-ups allowed","팝업 허용 중","ポップアップを許可中","弹出窗口：允许","快顯視窗：允許"); } }
        internal static string LocalPopupsHint { get { return Pick(
            "Allow pop-ups from this site for this session only",
            "이번에만 이 사이트의 팝업을 허용합니다",
            "このセッションに限り、同じオリジンのポップアップを許可します",
            "仅在此会话中允许同源弹出窗口",
            "僅在此工作階段允許相同來源的快顯視窗"); } }
        internal static string PopupsHint { get { return Pick(
            "Allow pop-ups for this session. Other HTTPS sites still need your approval.",
            "이번 세션에 팝업을 허용합니다. 다른 HTTPS 사이트는 따로 허용해야 합니다.",
            "このセッション中はポップアップを許可します。別の HTTPS サイトは個別に許可が必要です。",
            "在本次会话中允许弹出窗口。其他 HTTPS 网站仍需您单独允许。",
            "在這個工作階段允許快顯視窗。其他 HTTPS 網站仍需您個別允許。"); } }
        internal static string Popup { get { return Pick("Pop-up","팝업","ポップアップ","弹出窗口","快顯視窗"); } }

        internal static string ScriptWarning { get { return Pick(
            "Some features may not work","일부 기능이 작동하지 않을 수 있습니다",
            "一部の機能が使えない場合があります","部分功能可能无法使用","部分功能可能無法使用"); } }

        // Question before opening another site
        internal static string SiteTitle(bool popup)
        {
            return popup ? Pick("Open another site in a pop-up?","팝업에서 다른 사이트를 열까요?",
                    "ポップアップで別のサイトを開きますか？","要在弹出窗口中打开其他网站吗？","要在快顯視窗中開啟其他網站嗎？")
                : Pick("Go to another site?","다른 사이트로 이동할까요?",
                    "別のサイトに移動しますか？","要前往其他网站吗？","要前往其他網站嗎？");
        }
        internal static string SiteFirst { get { return Pick(
            "First site opened","처음 연 사이트","最初に開いたサイト","最初打开的网站","最初開啟的網站"); } }
        internal static string SiteFrom { get { return Pick(
            "Current site","현재 사이트","現在のサイト","当前网站","目前的網站"); } }
        internal static string SiteTo { get { return Pick(
            "Destination site","이동할 사이트","移動先のサイト","目标网站","要前往的網站"); } }
        internal static string SiteLong { get { return Pick(
            "This address is long. Check all of it, including the end.",
            "주소가 깁니다. 끝부분까지 모두 확인하세요.",
            "長いアドレスです。末尾まですべて確認してください。",
            "此地址较长。请完整核对，包括末尾部分。",
            "此網址較長。請完整核對，包括結尾部分。"); } }
        internal static string SiteScope { get { return Pick(
            "Allows every page on this site until you close this viewer. If you turn on pop-ups, it applies to them too.",
            "이 뷰어를 닫을 때까지 이 사이트의 모든 페이지를 허용합니다. 팝업 허용을 켜면 팝업에도 적용됩니다.",
            "このビューアーを閉じるまで、このサイトのすべてのページを許可します。ポップアップの許可をオンにすると、ポップアップにも適用されます。",
            "在您关闭此查看器之前，允许此网站的所有页面。如果开启弹出窗口，也适用于弹出窗口。",
            "在您關閉這個檢視器之前，允許此網站的所有網頁。如果開啟快顯視窗，也適用於快顯視窗。"); } }
        internal static string SiteWarning { get { return Pick(
            "Approved pages run in the IE engine and may run ActiveX controls. Only allow sites you trust.",
            "허용한 페이지는 IE 엔진에서 열리며 ActiveX가 실행될 수 있습니다. 신뢰하는 사이트만 허용하세요.",
            "許可したページは IE エンジンで開き、ActiveX が実行される場合があります。信頼できるサイトだけを許可してください。",
            "允许的页面会在 IE 引擎中打开，并可能运行 ActiveX 控件。请仅允许您信任的网站。",
            "允許的網頁會在 IE 引擎中開啟，並可能執行 ActiveX 控制項。請只允許您信任的網站。"); } }
        internal static string SiteAllow { get { return Pick(
            "Allow this site","이 사이트 허용","このサイトを許可","允许此网站","允許這個網站"); } }
        internal static string Cancel { get { return Pick("Cancel","취소","キャンセル","取消","取消"); } }

        internal static string Status(string page)
        {
            switch (page)
            {
                case "loading": return Pick("Connecting","연결 중","接続中","正在连接","連線中");
                case "blocked": return Pick("Other site blocked","다른 사이트로 이동 차단됨",
                    "別のサイトへの移動をブロックしました","已阻止前往其他网站","已封鎖前往其他網站");
                case "popup": return Pick("Pop-up blocked","팝업 차단됨","ポップアップをブロックしました",
                    "已阻止弹出窗口","已封鎖快顯視窗");
                case "timeout": return Pick("The site is slow to respond","응답이 지연됩니다",
                    "応答が遅れています","网站响应缓慢","網站回應緩慢");
                case "unverified": return Pick("Stopped, destination not confirmed","이동할 사이트를 확인하지 못해 중지됨",
                    "移動先を確認できないため停止しました","无法确认目标网站，已停止","無法確認目標網站，已停止");
                case "unsupported": return Pick("Stopped, navigation not supported","지원하지 않는 이동이라 중지됨",
                    "対応していない移動のため停止しました","不支持此导航方式，已停止","不支援此導覽方式，已停止");
                default: return Pick("Open","열림","表示中","已打开","已開啟");
            }
        }
    }
}
