# CompatTab – Legacy Web Viewer

[한국어](#한국어) · [English](#english) · [日本語](#日本語) · [简体中文](#简体中文) · [繁體中文](#繁體中文)

> **CompatTab 1.2.0** · [Build and test](BUILD.md#local-build)
>
> [Signed Windows installer](https://github.com/godxxy1229/CompatTab/releases/download/v1.2.0/CompatTab-Setup.exe) · [Source and checksums](https://github.com/godxxy1229/CompatTab/releases/tag/v1.2.0) · [Report an issue](https://github.com/godxxy1229/CompatTab/issues)
>
> **1.2.0** adds a per-tab IE7–IE11 selector and local Java plug-in checks. Use the matching Windows build for these features.
>
> The extension is not generally available in the Chrome Web Store. An unlisted item, opened only by direct link, is planned and depends on store review. For now, download [the 1.2.0 source archive](https://github.com/godxxy1229/CompatTab/archive/refs/tags/v1.2.0.zip), extract it, and load its **extension** folder in Chrome developer mode. Then install the signed Windows companion once. See [the installation steps](docs/guide/en.md#install).

**현재 설치 방법**

1. [1.2.0 소스 ZIP](https://github.com/godxxy1229/CompatTab/archive/refs/tags/v1.2.0.zip)을 풀고 폴더를 그대로 보관하세요.
2. Chrome 확장 프로그램 관리 화면에서 개발자 모드를 켜고 **압축해제된 확장 프로그램을 로드합니다**를 눌러 소스 안의 `extension` 폴더를 선택하세요.
3. [Windows 설치 파일](https://github.com/godxxy1229/CompatTab/releases/download/v1.2.0/CompatTab-Setup.exe)의 디지털 서명이 유효한지 확인한 뒤 실행하세요. Chrome에서 필요한 사이트를 열고 CompatTab 버튼을 누르세요.

Chrome 웹 스토어에서는 아직 일반 공개되지 않았습니다. 링크로만 열 수 있는 일부 공개 항목으로 준비하고 있으며 스토어 심사를 거쳐야 합니다. 설치 전 [사용 설명서](docs/guide/ko.md)와 [개인정보 안내](PRIVACY.md#한국어)를 읽어 주세요.

## 한국어

**CompatTab – 구형 웹사이트 뷰어**는 Internet Explorer 엔진이나 ActiveX가 필요한 사이트를 Chrome 탭 위치에 맞춘 Windows 뷰어로 여는 무료 비공식 프로그램입니다. **Windows 전용이며 무료 연결 프로그램을 별도로 설치해야 합니다.**

- 일반 웹사이트, 사내 업무 시스템, 장비 관리 페이지를 사전 등록 없이 열 수 있습니다.
- 1.2.0에서는 탭마다 IE7~IE11을 선택할 수 있습니다. Java 애플릿이 감지되면 32비트 Java 플러그인이 필요한지 확인합니다.
- 탭 전환에 맞춰 뷰어를 표시하고 문서 모드를 표시합니다. 뒤로, 앞으로, 팝업 허용, 별도 창 전환을 지원합니다.
- 도구 모음 버튼이나 뷰어에서 누르는 **F11**로 전체 화면을 켜고 **Esc**, **F11** 또는 위쪽 가운데의 **전체 화면 종료 (Esc)** 버튼으로 끝냅니다. 버튼은 2초 뒤 숨겨지며 포인터를 위쪽 가운데로 옮기면 다시 나타납니다. 탭의 버튼은 확장과 Windows 프로그램이 모두 1.1.5 이상일 때 표시됩니다.
- Chrome의 쿠키와 비밀번호를 옮기지 않으며 개발자 서버로 정보를 보내지 않습니다.

확장과 Windows 프로그램이 모두 1.1.5 이상이면 같은 사이트가 HTTP에서 HTTPS로 바뀌어도 계속 열고, 다른 HTTPS 사이트는 열기 전에 묻습니다. HTTPS를 강제하지 않으며, 일부 로그인은 도중에 중단될 수 있습니다. [자세히 보기](docs/guide/ko.md#다른-사이트로-이동)

스토어 링크가 제공되면 그 링크에서 확장을 추가하고 사이트에서 버튼을 누른 다음, 안내에 따라 `CompatTab-Setup.exe`를 한 번 설치합니다. 확인 화면이 나오면 주소를 확인하고 **CompatTab으로 열기**를 누르세요.

[사용 설명서](docs/guide/ko.md) · [개인정보 안내](PRIVACY.md#한국어) · [스토어 제출 체크리스트](docs/store/submission-checklist.ko.md)

## English

**CompatTab – Legacy Web Viewer** is a free, unofficial tool that opens sites needing the Internet Explorer engine or ActiveX in a Windows viewer placed over a Chrome tab. **It works only on Windows and needs a free companion app, installed separately.**

- Open public websites, intranets and device settings pages without registering sites first.
- In 1.2.0 each tab can select IE7 through IE11. The viewer checks for a 32-bit Java plug-in when it detects an applet.
- The viewer follows tab changes and shows the document mode. You can go back or forward, allow pop-ups and switch to a separate window.
- Click the full screen button or press **F11** in the viewer to fill the screen. Leave with **Esc**, **F11** or the **Exit full screen (Esc)** button at the top center. That button hides after 2 seconds and returns when you move the pointer to the top center. The button in the tab needs version 1.1.5 or later of both the extension and the Windows app.
- Chrome cookies and passwords are not transferred, and nothing is sent to a developer server.

With version 1.1.5 or later of both the extension and the Windows app, the viewer can follow a site from HTTP to HTTPS and asks before opening another HTTPS site. CompatTab does not force HTTPS, and some sign-ins may stop. [Details](docs/guide/en.md#moving-between-sites)

Once a store link is available, add the extension from that link, click its button on a site and follow the prompt to install `CompatTab-Setup.exe` once. If prompted, check the address and click **Open with CompatTab**.

[User guide](docs/guide/en.md) · [Privacy notice](PRIVACY.md#english)

## 日本語

**CompatTab – 旧式ウェブサイトビューア**は、Internet Explorer エンジンや ActiveX を必要とするサイトを、Chrome のタブに重ねて表示する Windows ビューアで開く無料の非公式ツールです。**Windows 専用で、無料の連携アプリを別途インストールする必要があります。**

- 一般のウェブサイト、社内システム、機器の管理画面を事前登録なしで開けます。
- 1.2.0 ではタブごとに IE7～IE11 を選べます。Java アプレットを検出すると、32 ビット版プラグインの有無を確認します。
- タブの切り替えに合わせてビューアを表示し、戻る、進む、ドキュメントモード、ポップアップ、別ウィンドウを操作できます。
- ツールバーのボタン、またはビューアで **F11** キーを押すと全画面になります。**Esc** または **F11** キー、または上部中央の**全画面を終了 (Esc)** ボタンで終了します。このボタンは 2 秒後に隠れ、ポインターを上部中央に移動すると再び表示されます。タブのボタンは、拡張機能と Windows アプリの両方が 1.1.5 以降の場合に表示されます。
- Chrome の Cookie やパスワードは引き継がれず、開発者のサーバーに情報を送ることもありません。

拡張機能と Windows アプリの両方が 1.1.5 以降の場合、同じサイトが HTTP から HTTPS に切り替わっても続行し、別の HTTPS サイトは開く前に確認します。HTTPS を強制することはありません。ログインが途中で止まる場合があります。[詳細](docs/guide/ja.md#別のサイトへの移動)

ストアのリンクが利用できるようになったら、そのリンクから拡張機能を追加し、サイト上でボタンをクリックして、案内に従い `CompatTab-Setup.exe` を一度インストールします。確認画面が表示されたら、アドレスを確認して **CompatTab で開く** をクリックします。

[ユーザーガイド](docs/guide/ja.md) · [プライバシーに関するお知らせ](PRIVACY.md#日本語)

## 简体中文

**CompatTab – 旧版网站查看器**是一款免费的非官方工具，可使用贴合 Chrome 标签页位置的 Windows 查看器，打开需要 Internet Explorer 引擎或 ActiveX 的网站。**仅支持 Windows，并且需要另行安装免费的配套应用。**

- 无需预先登记网站，即可打开公共网站、企业内网和设备管理页面。
- 1.2.0 版本支持为每个标签页选择 IE7 至 IE11。检测到 Java 小程序时，查看器会检查 32 位 Java 插件。
- 查看器随标签页切换显示，并提供后退、前进、文档模式、弹出窗口和独立窗口控制。
- 点击工具栏按钮或在查看器中按 **F11** 即可全屏。按 **Esc** 或 **F11**，或点击顶部中央的**退出全屏 (Esc)** 即可退出。该按钮会在 2 秒后隐藏，将指针移到顶部中央即可重新显示。标签页中的按钮仅在扩展程序和 Windows 应用均为 1.1.5 或更高版本时显示。
- 不会转移 Chrome 的 Cookie 和密码，也不会向开发者服务器发送信息。

扩展程序和 Windows 应用均为 1.1.5 或更高版本时，同一网站从 HTTP 转到 HTTPS 后可继续访问，打开其他 HTTPS 网站前会先询问您。CompatTab 不会强制使用 HTTPS，部分登录可能会中断。[了解详情](docs/guide/zh_CN.md#前往其他网站)

商店链接可用后，通过该链接添加扩展程序，在网站上点击按钮，并按照提示安装一次 `CompatTab-Setup.exe`。如出现确认提示，请核对网址并点击**使用 CompatTab 打开**。

[使用指南](docs/guide/zh_CN.md) · [隐私说明](PRIVACY.md#简体中文)

## 繁體中文

**CompatTab – 舊版網站檢視器**是一款免費的非官方工具，可使用貼合 Chrome 分頁位置的 Windows 檢視器，開啟需要 Internet Explorer 引擎或 ActiveX 的網站。**僅支援 Windows，而且需要另外安裝免費的配套應用程式。**

- 無須事先登錄網站，即可開啟公開網站、企業內網和裝置管理頁面。
- 1.2.0 版支援為各分頁選擇 IE7 至 IE11。偵測到 Java 小程式時，檢視器會檢查 32 位元 Java 外掛程式。
- 檢視器會隨分頁切換顯示，並提供上一頁、下一頁、文件模式、彈出式視窗和獨立視窗控制。
- 按一下工具列按鈕或在檢視器中按 **F11** 即可進入全螢幕。按 **Esc** 或 **F11**，或按一下頂端中央的**結束全螢幕 (Esc)** 即可結束。該按鈕會在 2 秒後隱藏，將指標移到頂端中央即可重新顯示。分頁中的按鈕只有在擴充功能和 Windows 應用程式都是 1.1.5 以上版本時才會顯示。
- 不會轉移 Chrome 的 Cookie 和密碼，也不會將資訊傳送到開發者伺服器。

擴充功能和 Windows 應用程式都是 1.1.5 以上版本時，同一網站從 HTTP 轉到 HTTPS 後可繼續使用，開啟其他 HTTPS 網站前會先詢問您。CompatTab 不會強制使用 HTTPS，部分登入可能會中斷。[了解詳情](docs/guide/zh_TW.md#前往其他網站)

商店連結可用後，透過該連結新增擴充功能，在網站上按一下按鈕，並依照提示安裝一次 `CompatTab-Setup.exe`。若出現確認提示，請核對網址並按一下**使用 CompatTab 開啟**。

[使用指南](docs/guide/zh_TW.md) · [隱私權說明](PRIVACY.md#繁體中文)

## Project files

| Document | Purpose |
| --- | --- |
| [BUILD.md](BUILD.md) | Build, test and package the project |
| [docs/store/listing](docs/store/listing) | Chrome Web Store text in five languages |
| [docs/store/privacy-disclosure.md](docs/store/privacy-disclosure.md) | Purpose, permission and data-use answers for the store dashboard |
| [docs/store/review-instructions.md](docs/store/review-instructions.md) | Instructions for store reviewers and release testers |
| [docs/store/submission-checklist.ko.md](docs/store/submission-checklist.ko.md) | Release checklist in Korean |

## License and credits

CompatTab is available under the [MIT License](LICENSE). Window placement and pop-up handling include work adapted from [XXXOneChen/ie-helper](https://github.com/XXXOneChen/ie-helper), also under the MIT License. Keep the copyright notices in [LICENSE](LICENSE) when you redistribute the project.

CompatTab is an independent project. It is not affiliated with, endorsed by or sponsored by Microsoft or Google. Internet Explorer, ActiveX, Windows, Microsoft Edge and Chrome are names or trademarks of their respective owners. No third-party ActiveX controls are included.
