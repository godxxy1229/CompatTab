# CompatTab – Legacy Web Viewer

[한국어](#한국어) · [English](#english) · [日本語](#日本語) · [简体中文](#简体中文) · [繁體中文](#繁體中文)

> **CompatTab 1.4.0** (Chrome extension and Windows app)
>
> [Add to Chrome](https://chromewebstore.google.com/detail/bhekndcladimmpioiinnpjlcofeoeiio) · [Windows installer](https://github.com/godxxy1229/CompatTab/releases/download/v1.4.0/CompatTab-Setup.exe)
>
> [Build and test](BUILD.md#local-build) · [Source and checksums](https://github.com/godxxy1229/CompatTab/releases/tag/v1.4.0) · [Report an issue](https://github.com/godxxy1229/CompatTab/issues)

## 한국어

**CompatTab – 구형 웹사이트 뷰어**는 Internet Explorer 엔진이나 ActiveX가 필요한 사이트를 Chrome 탭 위치에 맞춘 Windows 뷰어로 여는 무료 비공식 프로그램입니다. **Windows 전용입니다.**

[Chrome 웹 스토어에서 CompatTab을 추가](https://chromewebstore.google.com/detail/bhekndcladimmpioiinnpjlcofeoeiio?hl=ko)하고 신뢰하는 사이트에서 CompatTab 버튼을 누르세요.

> [향상된 세이프 브라우징](https://support.google.com/chrome_webstore/answer/2664769?hl=ko)에서 경고가 뜨면 이름과 권한을 확인하고 신뢰할 때만 설치하세요.

Windows 연결 프로그램이 없으면 [설치 파일](https://github.com/godxxy1229/CompatTab/releases/download/v1.4.0/CompatTab-Setup.exe)의 디지털 서명이 유효한지 확인한 뒤 실행하세요. **설치**를 한 번 누르고 CompatTab 탭으로 돌아가세요. 확인 화면이 나오면 주소를 살펴보고 **CompatTab으로 열기**를 누르세요.

Windows 연결 프로그램 1.2.0, 1.2.1, 1.3.0도 계속 사용할 수 있습니다. **이 탭으로 가져오기**를 사용하려면 확장 프로그램과 Windows 연결 프로그램이 모두 1.3.0 이상이어야 합니다.

- **별도 창**에서 작업한 뒤 원래 CompatTab 탭에서 **이 탭으로 가져오기**를 누르면 입력한 내용이 유지됩니다.
- 탭마다 IE7~IE11을 선택할 수 있습니다. Java 애플릿이 감지되면 32비트 Java 플러그인의 등록 여부를 확인합니다.
- 도구 모음의 사이트 주소를 누르면 **사이트 정보**에서 적용된 문서 모드를 확인하고 현재 사이트 주소만 복사할 수 있습니다.
- **세션 종료**를 누르면 한 번 더 묻습니다. 탭이나 뷰어 창을 직접 닫으면 확인 없이 종료됩니다.
- 뷰어에서 **F11**로 전체 화면을 켜고 **Esc** 또는 **F11**로 종료합니다.
- Windows 연결 프로그램에 전체 주소를 전달합니다. Chrome 쿠키와 비밀번호는 옮기지 않으며 개발자 서버로 정보를 보내지 않습니다.

같은 사이트가 HTTP에서 HTTPS로 바뀌어도 계속 열고, 다른 HTTPS 사이트는 열기 전에 묻습니다. HTTPS를 강제하지 않으며, 일부 로그인은 도중에 중단될 수 있습니다. [자세히 보기](docs/guide/ko.md#다른-사이트로-이동)

[사용 설명서](docs/guide/ko.md) · [개인정보 안내](PRIVACY.md#한국어) · [스토어 제출 체크리스트](docs/store/submission-checklist.ko.md)

## English

**CompatTab – Legacy Web Viewer** is a free, unofficial tool that opens sites needing the Internet Explorer engine or ActiveX in a Windows viewer placed over a Chrome tab. **Windows only.**

[Add CompatTab to Chrome](https://chromewebstore.google.com/detail/bhekndcladimmpioiinnpjlcofeoeiio?hl=en), then click CompatTab on a site you trust.

> [Enhanced Safe Browsing](https://support.google.com/chrome_webstore/answer/2664769?hl=en) may flag the extension as untrusted. Check its name and permissions and install only if you trust it.

If you need the Windows app, check that the [Windows installer](https://github.com/godxxy1229/CompatTab/releases/download/v1.4.0/CompatTab-Setup.exe) has a valid digital signature before running it. Click **Install** once and return to the CompatTab tab. If prompted, check the address and click **Open with CompatTab**.

You can keep using Windows app 1.2.0, 1.2.1 or 1.3.0. **Return to tab** requires version 1.3.0 or later of both the extension and the Windows app.

- After using **Separate window**, click **Return to tab** in the original CompatTab tab to keep your form entries.
- Choose IE7 through IE11 for each tab. The viewer checks for a 32-bit Java plug-in when it detects an applet.
- Click the site address in the toolbar to open **Site details**, check the active document mode or copy just the current site address.
- **End session** asks for confirmation. Closing the tab or viewer window directly ends the session without asking.
- Press **F11** in the viewer for full screen. Press **Esc** or **F11** to exit.
- The Windows app receives the full address. Chrome cookies and passwords stay in Chrome. Nothing is sent to a developer server.

The viewer can follow a site from HTTP to HTTPS and asks before opening another HTTPS site. CompatTab does not force HTTPS, and some sign-ins may stop. [Details](docs/guide/en.md#moving-between-sites)

[User guide](docs/guide/en.md) · [Privacy notice](PRIVACY.md#english)

## 日本語

**CompatTab – 旧式ウェブサイトビューア**は、Internet Explorer エンジンや ActiveX を必要とするサイトを、Chrome のタブに重ねて表示する Windows ビューアで開く無料の非公式ツールです。**Windows 専用です。**

[Chrome ウェブストアから CompatTab を追加](https://chromewebstore.google.com/detail/bhekndcladimmpioiinnpjlcofeoeiio?hl=ja)し、信頼できるサイトで CompatTab をクリックします。

> [セーフ ブラウジングの保護強化機能](https://support.google.com/chrome_webstore/answer/2664769?hl=ja)で警告が出たら、名前と権限を確認し、信頼できる場合のみインストールしてください。

Windows 連携アプリがない場合は、[インストーラー](https://github.com/godxxy1229/CompatTab/releases/download/v1.4.0/CompatTab-Setup.exe)のデジタル署名が有効であることを確認してから実行します。**インストール**を 1 回クリックし、CompatTab タブに戻ります。確認画面が表示されたら、アドレスを確認して **CompatTab で開く** をクリックします。

Windows 連携アプリ 1.2.0、1.2.1、1.3.0 も引き続き使えます。**このタブに戻す**には、拡張機能と Windows 連携アプリの両方が 1.3.0 以降である必要があります。

- **別ウィンドウ**で作業した後、元の CompatTab タブで**このタブに戻す**をクリックすると、入力内容を保ったまま戻れます。
- タブごとに IE7～IE11 を選べます。Java アプレットを検出すると、32 ビット版プラグインの有無を確認します。
- ツールバーのアドレスをクリックすると、**サイト情報**で適用中のドキュメントモードを確認したり、現在のサイトのアドレスだけをコピーしたりできます。
- **セッションを終了**をクリックすると確認が表示されます。タブやビューアのウィンドウを直接閉じると、確認なしで終了します。
- ビューアで **F11** キーを押すと全画面表示になり、**Esc** または **F11** キーで終了します。
- Windows 連携アプリにはアドレス全体が渡されます。Chrome の Cookie やパスワードは引き継がれず、開発者のサーバーに情報を送ることもありません。

同じサイトが HTTP から HTTPS に切り替わっても続行し、別の HTTPS サイトは開く前に確認します。HTTPS を強制することはありません。ログインが途中で止まる場合があります。[詳細](docs/guide/ja.md#別のサイトへの移動)

[ユーザーガイド](docs/guide/ja.md) · [プライバシーに関するお知らせ](PRIVACY.md#日本語)

## 简体中文

**CompatTab – 旧版网站查看器**是一款免费的非官方工具，可使用贴合 Chrome 标签页位置的 Windows 查看器，打开需要 Internet Explorer 引擎或 ActiveX 的网站。**仅支持 Windows。**

[从 Chrome 应用商店添加 CompatTab](https://chromewebstore.google.com/detail/bhekndcladimmpioiinnpjlcofeoeiio?hl=zh-CN)，然后在您信任的网站上点击 CompatTab。

> [安全浏览增强型保护](https://support.google.com/chrome_webstore/answer/2664769?hl=zh-Hans)可能会提示扩展程序不受信任。请核对名称和权限，确认可信后再安装。

如果尚未安装 Windows 配套应用，请先确认[安装程序](https://github.com/godxxy1229/CompatTab/releases/download/v1.4.0/CompatTab-Setup.exe)的数字签名有效，再运行安装程序。点击一次**安装**，然后返回 CompatTab 标签页。如果出现确认页面，请核对网址并点击**使用 CompatTab 打开**。

Windows 配套应用 1.2.0、1.2.1 和 1.3.0 仍可使用。要使用**移回此标签页**，扩展程序和 Windows 配套应用都需要 1.3.0 或更高版本。

- 在**独立窗口**中操作后，回到原来的 CompatTab 标签页，点击**移回此标签页**即可保留已填写的内容。
- 可为每个标签页选择 IE7 至 IE11。检测到 Java 小程序时，查看器会检查 32 位 Java 插件。
- 点击工具栏中的网站地址，在**网站详情**中查看实际使用的文档模式，或仅复制当前网站的地址。
- 点击**结束会话**时会要求确认。直接关闭标签页或查看器窗口会立即结束会话，无需确认。
- 在查看器中按 **F11** 进入全屏，按 **Esc** 或 **F11** 退出。
- Windows 配套应用会收到完整网址。CompatTab 不会转移 Chrome 的 Cookie 和密码，也不会向开发者服务器发送信息。

同一网站从 HTTP 转到 HTTPS 后可继续访问，打开其他 HTTPS 网站前会先询问您。CompatTab 不会强制使用 HTTPS，部分登录可能会中断。[了解详情](docs/guide/zh_CN.md#前往其他网站)

[使用指南](docs/guide/zh_CN.md) · [隐私说明](PRIVACY.md#简体中文)

## 繁體中文

**CompatTab – 舊版網站檢視器**是一款免費的非官方工具，可使用貼合 Chrome 分頁位置的 Windows 檢視器，開啟需要 Internet Explorer 引擎或 ActiveX 的網站。**僅支援 Windows。**

[從 Chrome 線上應用程式商店新增 CompatTab](https://chromewebstore.google.com/detail/bhekndcladimmpioiinnpjlcofeoeiio?hl=zh-TW)，然後在您信任的網站上按一下 CompatTab。

> [安全瀏覽加強防護功能](https://support.google.com/chrome_webstore/answer/2664769?hl=zh-Hant)可能會提示擴充功能不受信任。請核對名稱與權限，確認可信後再安裝。

如果尚未安裝 Windows 配套應用程式，請先確認[安裝程式](https://github.com/godxxy1229/CompatTab/releases/download/v1.4.0/CompatTab-Setup.exe)的數位簽章有效，再執行安裝程式。按一下**安裝**，然後返回 CompatTab 分頁。如果出現確認畫面，請核對網址並按一下**使用 CompatTab 開啟**。

Windows 配套應用程式 1.2.0、1.2.1 和 1.3.0 仍可使用。若要使用**移回這個分頁**，擴充功能和 Windows 配套應用程式都需要 1.3.0 或更新版本。

- 在**獨立視窗**中操作後，回到原本的 CompatTab 分頁，按一下**移回這個分頁**即可保留已填寫的內容。
- 可為各分頁選擇 IE7 至 IE11。偵測到 Java 小程式時，檢視器會檢查 32 位元 Java 外掛程式。
- 按一下工具列中的網站位址，在**網站詳細資料**中查看實際使用的文件模式，或只複製目前網站的位址。
- 按一下**結束工作階段**時會要求確認。直接關閉分頁或檢視器視窗時，工作階段會立即結束，不會詢問。
- 在檢視器中按 **F11** 進入全螢幕，按 **Esc** 或 **F11** 結束。
- Windows 配套應用程式會收到完整網址。CompatTab 不會轉移 Chrome 的 Cookie 和密碼，也不會將資訊傳送到開發者伺服器。

同一網站從 HTTP 轉到 HTTPS 後可繼續使用，開啟其他 HTTPS 網站前會先詢問您。CompatTab 不會強制使用 HTTPS，部分登入可能會中斷。[了解詳情](docs/guide/zh_TW.md#前往其他網站)

[使用指南](docs/guide/zh_TW.md) · [隱私權說明](PRIVACY.md#繁體中文)

## Project files

| Document | Purpose |
| --- | --- |
| [BUILD.md](BUILD.md) | Build and test the project, [create the offline demo](BUILD.md#offline-demo) or [test the source extension](BUILD.md#test-the-source-extension) |
| [docs/store/listing](docs/store/listing) | Chrome Web Store text in five languages |
| [docs/store/privacy-disclosure.md](docs/store/privacy-disclosure.md) | Purpose, permission and data-use answers for the store dashboard |
| [docs/store/review-instructions.md](docs/store/review-instructions.md) | Instructions for store reviewers and release testers |
| [docs/store/submission-checklist.ko.md](docs/store/submission-checklist.ko.md) | Release checklist in Korean |

## License and credits

CompatTab is available under the [MIT License](LICENSE). Window placement and pop-up handling include work adapted from [XXXOneChen/ie-helper](https://github.com/XXXOneChen/ie-helper), also under the MIT License. Keep the copyright notices in [LICENSE](LICENSE) when you redistribute the project.

CompatTab is an independent, unofficial project. Product names and trademarks belong to their respective owners. No third-party ActiveX controls are included.
