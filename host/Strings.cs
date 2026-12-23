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
        internal static string Trust { get { return Pick(
            "ActiveX controls may run. Only open sites you trust.",
            "ActiveX가 실행될 수 있습니다. 신뢰하는 사이트만 여세요.",
            "ActiveX が実行される場合があります。信頼できるサイトだけを開いてください。",
            "可能会运行 ActiveX 控件。请仅打开您信任的网站。",
            "可能會執行 ActiveX 控制項。請只開啟您信任的網站。"); } }
        internal static string BadAddress { get { return Pick(
            "Check the address. Enter any user name and password on the page itself.",
            "주소를 확인하세요. 아이디와 암호는 페이지에서 입력하세요.",
            "アドレスを確認してください。ユーザー名とパスワードはページ上で入力してください。",
            "请检查地址。用户名和密码请在网页中输入。",
            "請檢查網址。使用者名稱和密碼請在網頁中輸入。"); } }

        // Detached window
        internal static string Back { get { return Pick("Back","뒤로","戻る","后退","上一頁"); } }
        internal static string Forward { get { return Pick("Forward","앞으로","進む","前进","下一頁"); } }
        internal static string Reload { get { return Pick(
            "Starting address (F5)","처음 주소 (F5)","最初のアドレス (F5)","初始地址 (F5)","起始網址 (F5)"); } }
        internal static string PopupsOff { get { return Pick(
            "Pop-ups blocked","팝업 차단","ポップアップをブロック中","弹出窗口：阻止","快顯視窗：封鎖"); } }
        internal static string PopupsOn { get { return Pick(
            "Pop-ups allowed","팝업 허용 중","ポップアップを許可中","弹出窗口：允许","快顯視窗：允許"); } }
        internal static string PopupsHint { get { return Pick(
            "Allow pop-ups from this site for this session only",
            "이 세션에서 같은 출처의 팝업만 허용합니다",
            "このセッションに限り、同じオリジンのポップアップを許可します",
            "仅在此会话中允许同源弹出窗口",
            "僅在此工作階段允許相同來源的快顯視窗"); } }
        internal static string Popup { get { return Pick("Pop-up","팝업","ポップアップ","弹出窗口","快顯視窗"); } }

        internal static string Status(string page)
        {
            switch (page)
            {
                case "loading": return Pick("Connecting","연결 중","接続中","正在连接","連線中");
                case "blocked": return Pick("Blocked: different origin","다른 출처로 이동 차단",
                    "別のオリジンへの移動をブロックしました","已阻止跳转到其他来源","已封鎖前往其他來源");
                case "popup": return Pick("Pop-up blocked","팝업 차단됨","ポップアップをブロックしました",
                    "已阻止弹出窗口","已封鎖快顯視窗");
                case "timeout": return Pick("The site is slow to respond","응답이 지연됩니다",
                    "応答が遅れています","网站响应缓慢","網站回應緩慢");
                default: return Pick("Open","열림","表示中","已打开","已開啟");
            }
        }
    }
}
