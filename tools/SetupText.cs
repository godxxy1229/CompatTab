using System;
using System.Collections.Generic;
using System.Globalization;

namespace CompatTab
{
    internal enum SetupMessage
    {
        WindowTitle, Subtitle, Language,
        ReadyTitle, ReadyDetail, InstalledTitle, InstalledDetail, OlderTitle, OlderDetail, NewerTitle, NewerDetail,
        RepairTitle, RepairDetail, OtherTitle, OtherDetail, DoneDetail, RemovedTitle, RemovedDetail,
        OtherCopyDetail, RemoveCopy, ConfirmRemoveCopy, RemovedCopyTitle, RemovedCopyDetail,
        IeOption, IeHint, Footer,
        Install, Update, Reinstall, Repair, Remove, Close, Working, ConfirmRemove,
        KeptIeMode, KeptFolder,
        Failed, RollbackIncomplete, PackageDamaged, AppRunning, SetupBusy, FileConflict,
        Options, DoneTitle, CheckFailed, CheckAgain
    }

    internal sealed class SetupText
    {
        internal static readonly string[] LanguageNames = { "English", "한국어", "日本語", "简体中文", "繁體中文" };
        static readonly string[] Fonts = { "Segoe UI", "Malgun Gothic", "Yu Gothic UI", "Microsoft YaHei UI", "Microsoft JhengHei UI" };
        static readonly Dictionary<SetupMessage, string[]> Table = CreateTable();

        readonly int language;

        internal SetupText(int language) { this.language = language; }

        internal string FontName { get { return Fonts[language]; } }
        internal string this[SetupMessage message] { get { return Table[message][language]; } }

        internal string Format(SetupMessage message, params object[] values)
        {
            return string.Format(CultureInfo.InvariantCulture, this[message], values);
        }

        // Follows the Windows display language. Anything unsupported uses English.
        internal static int DetectLanguage() { return DetectLanguage(CultureInfo.CurrentUICulture.Name); }

        internal static int DetectLanguage(string culture)
        {
            string[] parts = culture.ToLowerInvariant().Split('-');
            switch (parts[0])
            {
                case "ko": return 1;
                case "ja": return 2;
                case "zh":
                    foreach (string part in parts)
                    {
                        if (part == "hans") return 3;
                        if (part == "hant" || part == "cht" || part == "tw" || part == "hk" || part == "mo") return 4;
                    }
                    return 3;
                default: return 0;
            }
        }

        internal string Describe(SetupException error)
        {
            if (error.FileConflict) return this[SetupMessage.FileConflict] + "\n" + error.Detail;
            switch (error.Code)
            {
                case SetupCode.OtherLocation: return this[SetupMessage.OtherTitle] + "\n" + Format(SetupMessage.OtherDetail, error.Detail);
                case SetupCode.NewerInstalled:
                    return Format(SetupMessage.NewerTitle, error.Detail) + "\n" + Format(SetupMessage.NewerDetail, ReleaseInfo.Version);
                case SetupCode.PackageDamaged: return this[SetupMessage.PackageDamaged];
                case SetupCode.AppRunning: return this[SetupMessage.AppRunning];
                case SetupCode.SetupBusy: return this[SetupMessage.SetupBusy];
                case SetupCode.RollbackIncomplete: return this[SetupMessage.RollbackIncomplete] + "\n\n" + error.Detail;
                default: return this[SetupMessage.Failed] + "\n\n" + error.Detail;
            }
        }

        internal string Notes(SetupResult result)
        {
            var notes = new List<string>();
            if (result.KeptIeMode != null) notes.Add(Format(SetupMessage.KeptIeMode, result.KeptIeMode));
            if (result.KeptFolder) notes.Add(this[SetupMessage.KeptFolder]);
            return string.Join("\n", notes);
        }

        static Dictionary<SetupMessage, string[]> CreateTable()
        {
            var table = new Dictionary<SetupMessage, string[]>();
            Action<SetupMessage, string, string, string, string, string> add =
                (message, en, ko, ja, zhCn, zhTw) => table.Add(message, new[] { en, ko, ja, zhCn, zhTw });

            add(SetupMessage.WindowTitle, "CompatTab Setup", "CompatTab 설치", "CompatTab セットアップ", "CompatTab 安装程序", "CompatTab 安裝程式");
            add(SetupMessage.Subtitle,
                "Open older websites from Chrome.",
                "Chrome에서 구형 웹사이트를 열 수 있습니다.",
                "Chrome から古いサイトを開けます。",
                "可从 Chrome 打开旧版网站。",
                "可從 Chrome 開啟舊版網站。");
            add(SetupMessage.Language, "Language", "언어", "言語", "语言", "語言");

            add(SetupMessage.ReadyTitle,
                "Install the Windows app ({0})", "Windows 연결 프로그램 설치 ({0})", "Windows 連携アプリのインストール ({0})",
                "安装 Windows 配套应用 ({0})", "安裝 Windows 配套應用程式 ({0})");
            add(SetupMessage.ReadyDetail,
                "Connects to Chrome for your Windows account only. No admin rights needed.",
                "현재 계정에서만 Chrome에 연결합니다. 관리자 권한은 필요 없습니다.",
                "現在の Windows アカウントでのみ、このアプリを Chrome に接続します。管理者権限は不要です。",
                "仅为当前 Windows 用户将此应用连接到 Chrome，无需管理员权限。",
                "僅為目前的 Windows 使用者將此應用程式連接到 Chrome，無需系統管理員權限。");
            add(SetupMessage.InstalledTitle,
                "CompatTab {0} is installed", "CompatTab {0} 버전이 설치되어 있습니다", "CompatTab {0} はインストール済みです",
                "已安装 CompatTab {0}", "已安裝 CompatTab {0}");
            add(SetupMessage.InstalledDetail,
                "Click the CompatTab icon in Chrome to open the current page.",
                "Chrome에서 CompatTab 아이콘을 누르면 현재 페이지를 열 수 있습니다.",
                "Chrome の CompatTab アイコンをクリックすると、現在のページを開けます。",
                "在 Chrome 中点击 CompatTab 图标，即可打开当前页面。",
                "在 Chrome 中按一下 CompatTab 圖示，即可開啟目前的頁面。");
            add(SetupMessage.OlderTitle,
                "CompatTab {0} can be updated to {1}", "CompatTab {0} 버전을 {1} 버전으로 업데이트할 수 있습니다", "CompatTab {0} を {1} に更新できます",
                "可以将 CompatTab {0} 更新到 {1}", "可以將 CompatTab {0} 更新至 {1}");
            add(SetupMessage.OlderDetail,
                "Keep the update instructions open. Close other CompatTab tabs and windows.",
                "업데이트 안내 탭은 그대로 두고 다른 CompatTab 탭과 창을 닫으세요.",
                "更新案内のタブは残し、他の CompatTab タブとウィンドウを閉じてください。",
                "保留更新提示页，关闭其他 CompatTab 标签页和窗口。",
                "保留更新說明分頁，關閉其他 CompatTab 分頁和視窗。");
            add(SetupMessage.CheckFailed,
                "Couldn’t check the installation", "설치 상태를 확인할 수 없습니다", "インストール状況を確認できません",
                "无法检查安装状态", "無法檢查安裝狀態");
            add(SetupMessage.CheckAgain,
                "Close this window and run setup again.", "이 창을 닫고 설치 파일을 다시 실행하세요.",
                "この画面を閉じ、セットアップを再度実行してください。", "请关闭此窗口并重新运行安装程序。", "請關閉此視窗，再次執行安裝程式。");
            add(SetupMessage.NewerTitle,
                "A newer version, CompatTab {0}, is installed", "더 새로운 CompatTab {0} 버전이 설치되어 있습니다", "より新しい CompatTab {0} がインストールされています",
                "已安装较新版本的 CompatTab {0}", "已安裝較新版本的 CompatTab {0}");
            add(SetupMessage.NewerDetail,
                "This setup file is older ({0}), so nothing was changed. To remove CompatTab, open Installed apps in Windows Settings.",
                "이 설치 파일은 이전 버전({0})이어서 아무것도 변경하지 않았습니다. CompatTab을 제거하려면 Windows 설정의 설치된 앱을 여세요.",
                "このセットアップ ファイルは古いバージョン ({0}) のため、何も変更していません。CompatTab を削除するには、Windows の設定で［インストールされているアプリ］を開いてください。",
                "此安装文件版本较旧（{0}），因此未做任何更改。如需卸载 CompatTab，请在 Windows 设置中打开“已安装的应用”。",
                "此安裝檔版本較舊（{0}），因此未做任何變更。若要移除 CompatTab，請在 Windows 設定中開啟「已安裝的應用程式」。");
            add(SetupMessage.RepairTitle,
                "CompatTab needs repair", "CompatTab을 복구해야 합니다", "CompatTab の修復が必要です", "需要修复 CompatTab", "需要修復 CompatTab");
            add(SetupMessage.RepairDetail,
                "Some files or settings are missing. Select Repair to restore them.",
                "일부 파일이나 설정이 없습니다. 복구를 누르면 다시 만듭니다.",
                "一部のファイルまたは設定が見つかりません。［修復］を選択すると復元されます。",
                "缺少部分文件或设置。选择“修复”即可恢复。",
                "缺少部分檔案或設定。選取「修復」即可還原。");
            add(SetupMessage.OtherTitle,
                "Chrome uses CompatTab from another folder", "Chrome에 다른 폴더의 CompatTab이 등록되어 있습니다", "Chrome には別のフォルダーの CompatTab が登録されています",
                "Chrome 已注册其他文件夹中的 CompatTab", "Chrome 已註冊其他資料夾中的 CompatTab");
            add(SetupMessage.OtherDetail,
                "Remove that registration first, then run this setup again.\n{0}",
                "먼저 기존 등록을 제거한 뒤 이 설치 파일을 다시 실행하세요.\n{0}",
                "先にその登録を削除してから、このセットアップをもう一度実行してください。\n{0}",
                "请先移除该注册，然后重新运行此安装程序。\n{0}",
                "請先移除該註冊，然後重新執行此安裝程式。\n{0}");
            add(SetupMessage.OtherCopyDetail,
                "Only the copy in this folder can be removed.\n{0}\n\nChrome will keep this registration.\n{1}",
                "아래 폴더의 설치본만 제거할 수 있습니다.\n{0}\n\nChrome에 등록된 다음 경로는 유지됩니다.\n{1}",
                "削除できるのは次のフォルダーのコピーだけです。\n{0}\n\nChrome には次の登録が残ります。\n{1}",
                "只能卸载以下文件夹中的 CompatTab。\n{0}\n\nChrome 将保留以下注册信息。\n{1}",
                "只能移除下列資料夾中的 CompatTab。\n{0}\n\nChrome 將保留下列註冊資訊。\n{1}");
            add(SetupMessage.DoneTitle, "Installation complete", "설치 완료", "インストール完了", "安装完成", "安裝完成");
            add(SetupMessage.DoneDetail,
                "Return to the CompatTab tab in Chrome.",
                "Chrome의 CompatTab 탭으로 돌아가세요.",
                "Chrome の CompatTab タブに戻ってください。",
                "请返回 Chrome 中的 CompatTab 标签页。",
                "請返回 Chrome 中的 CompatTab 分頁。");
            add(SetupMessage.RemovedTitle, "CompatTab was removed", "CompatTab을 제거했습니다", "CompatTab を削除しました", "已卸载 CompatTab", "已移除 CompatTab");
            add(SetupMessage.RemovedDetail,
                "If you no longer need the extension, remove it from Chrome too.",
                "확장 프로그램도 필요 없다면 Chrome에서 삭제하세요.",
                "拡張機能も不要な場合は、Chrome から削除してください。",
                "如果不再需要扩展程序，请同时从 Chrome 中移除。",
                "如果不再需要擴充功能，請一併從 Chrome 中移除。");
            add(SetupMessage.RemovedCopyTitle, "Only this copy was removed", "이 설치본만 제거했습니다",
                "このコピーのみ削除しました", "仅卸载了此副本", "僅移除了此副本");
            add(SetupMessage.RemovedCopyDetail,
                "{0}\n\nThe other folder is still registered in Chrome.\n{1}",
                "{0}\n\n다음 경로는 Chrome에 계속 등록되어 있습니다.\n{1}",
                "{0}\n\n別のフォルダーは引き続き Chrome に登録されています。\n{1}",
                "{0}\n\nChrome 已保留另一个文件夹的注册信息。\n{1}",
                "{0}\n\nChrome 已保留另一個資料夾的註冊資訊。\n{1}");

            add(SetupMessage.Options, "Options", "설치 옵션", "インストール オプション", "安装选项", "安裝選項");
            add(SetupMessage.IeOption,
                "Use IE11 by default (recommended)", "IE11을 기본으로 사용 (권장)", "既定で IE11 を使用 (推奨)", "默认使用 IE11（推荐）", "預設使用 IE11（建議）");
            add(SetupMessage.IeHint,
                "Applies only to CompatTab. You can choose IE7 to IE11 in each tab.",
                "CompatTab에만 적용됩니다. 각 탭에서 IE7~IE11을 선택할 수 있습니다.",
                "CompatTab だけに適用されます。タブごとに IE7～IE11 を選べます。",
                "仅用于 CompatTab。每个标签页可单独选择 IE7 至 IE11。",
                "僅用於 CompatTab。每個分頁可單獨選擇 IE7 至 IE11。");
            add(SetupMessage.FileConflict,
                "Setup kept an existing file. Move or rename it and try again.",
                "같은 이름의 파일이 있어 설치를 멈췄습니다. 파일을 옮기거나 이름을 바꾸고 다시 시도하세요.",
                "同名のファイルがあります。移動または名前を変更して再試行してください。",
                "已保留同名文件。请将其移动或重命名后重试。",
                "已保留同名檔案。請將其移動或重新命名後再試一次。");
            add(SetupMessage.Footer, "Install location", "설치 위치", "インストール先", "安装位置", "安裝位置");

            add(SetupMessage.Install, "Install", "설치", "インストール", "安装", "安裝");
            add(SetupMessage.Update, "Update", "업데이트", "更新", "更新", "更新");
            add(SetupMessage.Reinstall, "Reinstall", "다시 설치", "再インストール", "重新安装", "重新安裝");
            add(SetupMessage.Repair, "Repair", "복구", "修復", "修复", "修復");
            add(SetupMessage.Remove, "Remove", "제거", "削除", "卸载", "移除");
            add(SetupMessage.RemoveCopy, "Remove this copy only", "이 설치본만 제거", "このコピーのみ削除", "仅卸载此副本", "僅移除此副本");
            add(SetupMessage.Close, "Close", "닫기", "閉じる", "关闭", "關閉");
            add(SetupMessage.Working, "Working…", "처리 중…", "処理中…", "正在处理…", "處理中…");
            const string enNotice = "\n\nClose all CompatTab tabs and windows first. Website data and ActiveX controls stay on this PC.";
            const string koNotice = "\n\n먼저 CompatTab 탭과 창을 모두 닫으세요. 웹사이트 데이터와 ActiveX 컨트롤은 PC에 남습니다.";
            const string jaNotice = "\n\n先に CompatTab のタブとウィンドウをすべて閉じてください。Web サイトのデータと ActiveX コントロールは PC に残ります。";
            const string cnNotice = "\n\n请先关闭所有 CompatTab 标签页和窗口。网站数据和 ActiveX 控件会保留在电脑上。";
            const string twNotice = "\n\n請先關閉所有 CompatTab 分頁和視窗。網站資料和 ActiveX 控制項會保留在電腦上。";
            add(SetupMessage.ConfirmRemove,
                "Remove CompatTab from this PC?" + enNotice,
                "이 PC에서 CompatTab을 제거할까요?" + koNotice,
                "この PC から CompatTab を削除しますか？" + jaNotice,
                "要从此电脑卸载 CompatTab 吗？" + cnNotice,
                "要從這部電腦移除 CompatTab 嗎？" + twNotice);
            add(SetupMessage.ConfirmRemoveCopy,
                "Remove only the copy of CompatTab in this folder?\n{0}\n\nThe other folder will stay registered in Chrome." + enNotice,
                "아래 폴더의 CompatTab만 제거할까요?\n{0}\n\n다른 폴더의 Chrome 등록은 유지됩니다." + koNotice,
                "次のフォルダーの CompatTab だけを削除しますか？\n{0}\n\n別のフォルダーの登録は Chrome に残ります。" + jaNotice,
                "仅卸载以下文件夹中的 CompatTab 吗？\n{0}\n\nChrome 将保留另一个文件夹的注册信息。" + cnNotice,
                "只移除下列資料夾中的 CompatTab 嗎？\n{0}\n\nChrome 將保留另一個資料夾的註冊資訊。" + twNotice);

            add(SetupMessage.KeptIeMode,
                "The existing IE mode setting for CompatTab ({0}) was kept.",
                "기존 CompatTab IE 모드 설정({0})을 유지했습니다.",
                "CompatTab の既存の IE モード設定 ({0}) を維持しました。",
                "已保留 CompatTab 原有的 IE 模式设置（{0}）。",
                "已保留 CompatTab 原有的 IE 模式設定（{0}）。");
            add(SetupMessage.KeptFolder,
                "The installation folder was kept because it contains other files.",
                "설치 폴더에 다른 파일이 있어 폴더는 남겨 두었습니다.",
                "インストール フォルダーに他のファイルがあるため、フォルダーを残しました。",
                "安装文件夹中还有其他文件，因此已保留该文件夹。",
                "安裝資料夾中還有其他檔案，因此已保留該資料夾。");

            add(SetupMessage.Failed,
                "Setup could not finish. Any changes were undone.",
                "작업을 마치지 못해 이전 상태로 되돌렸습니다.",
                "処理を完了できなかったため、以前の状態に戻しました。",
                "操作未能完成，已恢复到之前的状态。",
                "作業未能完成，已還原到先前的狀態。");
            add(SetupMessage.RollbackIncomplete,
                "Setup could not finish, and some changes could not be undone. Restart Windows and run setup again.",
                "작업을 마치지 못했고 일부 항목을 되돌리지 못했습니다. Windows를 다시 시작한 뒤 설치 파일을 다시 실행하세요.",
                "処理を完了できず、一部の項目を元に戻せませんでした。Windows を再起動してから、セットアップをもう一度実行してください。",
                "操作未能完成，且部分项目无法恢复。请重启 Windows，然后重新运行安装程序。",
                "作業未能完成，且部分項目無法還原。請重新啟動 Windows，然後重新執行安裝程式。");
            add(SetupMessage.PackageDamaged,
                "This setup file is incomplete or damaged. Download it again.",
                "설치 파일이 손상되었거나 완전하지 않습니다. 다시 내려받으세요.",
                "セットアップ ファイルが不完全か、破損しています。もう一度ダウンロードしてください。",
                "安装文件不完整或已损坏。请重新下载。",
                "安裝檔不完整或已損毀。請重新下載。");
            add(SetupMessage.AppRunning,
                "Save your work, close the tabs and windows using the CompatTab viewer, and try again.",
                "작업을 저장하고 CompatTab 뷰어가 열린 탭과 창을 닫은 뒤 다시 시도하세요.",
                "作業を保存し、CompatTab ビューアーを使用中のタブとウィンドウを閉じてから、もう一度お試しください。",
                "请保存工作，关闭正在使用 CompatTab 查看器的标签页和窗口，然后重试。",
                "請儲存工作，關閉正在使用 CompatTab 檢視器的分頁和視窗，然後再試一次。");
            add(SetupMessage.SetupBusy,
                "Another CompatTab setup is running. Wait for it to finish, then try again.",
                "다른 CompatTab 설치 작업이 진행 중입니다. 끝난 뒤 다시 시도하세요.",
                "別の CompatTab セットアップが処理中です。完了してから、もう一度お試しください。",
                "另一个 CompatTab 安装程序正在运行。请等待其完成后重试。",
                "另一個 CompatTab 安裝程式正在執行。請等候完成後再試一次。");
            return table;
        }
    }
}
