# CompatTab Privacy Notice

[한국어](#한국어) · [English](#english) · [日本語](#日本語) · [简体中文](#简体中文) · [繁體中文](#繁體中文)

Effective 2026-12-27 (KST) for extension 1.4.0 and Windows app 1.4.0. This notice also covers versions 1.2.0, 1.2.1 and 1.3.0 of both components, extension versions 1.1.2 through 1.1.6 and Windows app versions 1.1.0 and 1.1.3 through 1.1.6. Current site reporting and site approval in extension sessions require both components to be 1.1.5 or later.

[Project support](https://github.com/godxxy1229/CompatTab/issues) is public. Do not post private addresses, screenshots, access codes or credentials.

## 한국어

CompatTab은 사용자가 고른 웹사이트를 열기 위해 그 주소를 같은 PC의 Windows 연결 프로그램에 전달합니다. 개발자가 운영하는 서버로 보내는 정보는 없으며 계정, 광고, 사용 통계 수집 기능도 없습니다.

### 처리하는 정보

- **웹사이트 주소.** 사용자가 CompatTab 버튼을 누르거나 주소를 직접 입력할 때 사용합니다. 경로, 쿼리, 프래그먼트까지 포함한 전체 주소이므로 주소 안에 개인정보나 인증 코드가 있으면 함께 전달됩니다. Windows 뷰어는 세션이 끝날 때까지 메모리에서 사용합니다. CompatTab은 주소를 파일이나 확장 저장소에 기록하지 않습니다. 세션 중에는 도구 모음에 사이트 출처가, 탭 제목에 호스트 이름이 표시됩니다. 1.2.0부터 확장은 모드 변경을 지원하는 경우 처음 주소를 세션 종료 또는 요청 취소까지 메모리에서만 보관합니다. 모드 변경을 확인하면 이 주소를 새 뷰어에 전달합니다.
- **뷰어 제어 정보.** 탭의 표시 영역 크기, 도구 모음 높이, 탭 표시 여부와 이동, 팝업, 창 제어 요청을 Windows 프로그램에 전달합니다. 프로그램은 버전, 사용 가능한 모드, 실제 문서 모드와 화면 상태를 확장에 알려 줍니다.
- **Java (1.2.0)** Windows 뷰어는 열린 문서에서 Java 애플릿 관련 태그와 속성을 확인합니다. 감지 시 이 PC의 32비트 플러그인 등록과 파일 유무를 확인해 상태만 확장에 전달합니다.
- **현재 사이트.** 확장과 Windows 프로그램이 모두 1.1.5 이상이면 프로그램이 뷰어 본 화면의 프로토콜, 호스트, 포트를 확장에 알려 현재 사이트를 표시합니다. 이동한 페이지의 전체 주소, 경로, 쿼리와 팝업 주소는 보내지 않습니다. 확장은 이 정보를 세션이 끝날 때까지 메모리에만 둡니다.
- **사이트 허용.** 둘 다 1.1.5 이상이면 링크나 스크립트가 아직 허용하지 않은 다른 HTTPS 사이트를 열기 전에 Windows 프로그램이 묻습니다. 같은 호스트에서 HTTP를 HTTPS로 전환할 때 양쪽 모두 기본 포트를 쓰면 따로 묻지 않습니다. 허용 기록은 해당 뷰어의 메모리에만 있고 파일로 저장하지 않습니다.
- **첫 확인 여부.** 확장의 로컬 저장소(localStorage)에 `confirmed.v1`이라는 이름으로 값 `1`만 저장합니다. 확장 1.3.0과 1.4.0은 선택한 IE 모드의 Windows 연결 프로그램에 열기 요청(`open`)을 성공적으로 보낸 뒤에만 저장합니다. 모드 확인이 실패하거나 취소되면 새 기록을 남기지 않습니다. 확장 1.2.0과 1.2.1에서는 **CompatTab으로 열기**를 누를 때 저장합니다. 이 기록은 이후 사설 IPv4 주소를 바로 여는 데 사용합니다. 웹사이트 주소, 시각, 사용자 식별 정보는 들어 있지 않고 외부로 전송하지 않습니다. Chrome에서 확장을 삭제하면 함께 지워집니다.

연결 프로그램의 설치 여부와 버전을 확인할 때는 확장의 표시 언어만 보내고 주소는 보내지 않습니다. 확인이 끝나면 주소 사용 안내와 **CompatTab으로 열기** 버튼을 함께 표시하고, 처음에는 이 버튼을 눌러야 주소를 전달합니다. 첫 확인 기록이 저장된 뒤에는 사설 IPv4 사이트에서 확장 버튼을 누르면 주소가 바로 전달됩니다. 다른 주소는 매번 **CompatTab으로 열기**를 눌러야 전달됩니다. Chrome의 쿠키, 비밀번호, 방문 기록, 폼 내용, 페이지 내용은 읽거나 옮기지 않습니다.

### 확장 1.4.0의 사이트 정보와 탭 제어

- **사이트 주소 복사**를 눌렀을 때만 확장이 이 PC의 클립보드에 주소를 씁니다(`navigator.clipboard.writeText`). 연결된 Windows 프로그램을 통해 마지막으로 확인한 본 화면의 출처(프로토콜, 호스트, 포트)만 복사합니다. 로그인 정보, 경로, 쿼리, 프래그먼트와 팝업 주소는 제외합니다. 확장은 클립보드를 읽거나 클립보드 권한을 요청하지 않습니다. 운영체제 설정에 따라 복사한 내용이 보관되거나 동기화될 수 있습니다.
- **새 탭에서 주소 입력**을 누르면 기존 주소나 입력 내용을 전달하지 않고 빈 뷰어 탭을 엽니다. 복사하거나 빈 탭을 열 때 확장은 웹사이트에 요청을 보내거나 별도 기록을 저장하지 않습니다.
- **이 탭으로 가져오기**를 누르면 별도 창으로 분리한 뷰어가 원래 탭으로 돌아옵니다. 확장은 주소를 다시 보내거나 페이지 입력 내용을 읽지 않습니다. Windows 연결 프로그램 1.2.0, 1.2.1, 1.3.0도 계속 사용할 수 있지만, 이 기능은 확장과 연결 프로그램이 모두 1.3.0 이상일 때만 사용할 수 있습니다.

### 권한

- **activeTab** — 버튼을 누른 순간 현재 탭의 주소를 확인합니다.
- **nativeMessaging** — 같은 PC에 설치된 CompatTab Windows 프로그램과 통신합니다.

### 웹사이트, Windows, ActiveX

웹사이트 접속은 Windows의 IE 구성 요소가 담당합니다. 사이트는 IP 주소처럼 일반적인 접속 정보를 받습니다. 사이트, Windows, ActiveX 컨트롤, 네트워크 관리자가 쿠키, 캐시, 접속 기록을 따로 보관할 수 있으며 CompatTab을 제거해도 이 정보는 지워지지 않습니다.

이동한 사이트는 이전 페이지가 주소나 폼에 담아 보낸 내용도 받습니다. 리디렉션은 CompatTab이 확인하거나 멈추기 전에 다른 서버에 연결될 수 있습니다. 사이트 허용은 페이지 리소스나 ActiveX 컨트롤의 통신을 제한하지 않습니다.

### PC에 저장되는 항목

- `%LOCALAPPDATA%\Programs\CompatTab`의 프로그램 파일과 연결 등록 파일
- 현재 사용자 레지스트리 `HKCU\…\Chrome\NativeMessagingHosts\org.compattab.viewer`
- 호환 모드별 연결 등록과 IE 설정 (1.2.0) — `org.compattab.viewer.ie7` … `org.compattab.viewer.ie11`, `FEATURE_BROWSER_EMULATION` / `CompatTabIE7.exe` … `CompatTabIE11.exe`
- Windows 설정의 앱 목록에 표시하기 위한 현재 사용자 키 `HKCU\…\Windows\CurrentVersion\Uninstall\CompatTab`
- IE11 옵션을 선택한 경우 현재 사용자 `FEATURE_BROWSER_EMULATION` 키의 `CompatTab.exe` 값

Windows 설정이나 설치 프로그램에서 제거하면 이 설치 프로그램이 만든 항목을 삭제합니다. Windows 보안 영역과 ActiveX 허용 정책은 변경하지 않습니다.

### 다운로드와 업데이트

CompatTab은 원격 서버에서 버전을 확인하지 않습니다. Chrome 웹 스토어에서 설치한 확장은 Chrome이 업데이트합니다. 사용자가 설치 파일 다운로드를 누르면 파일을 제공하는 웹사이트가 IP 주소 등 일반적인 접속 정보를 받습니다.

### 공유와 이용 제한

처리한 정보를 판매하거나 광고, 신용 평가에 사용하지 않습니다. 정보 이용은 제한적 사용 요건을 포함한 Chrome 웹 스토어 사용자 데이터 정책을 따릅니다. [문의 게시판](https://github.com/godxxy1229/CompatTab/issues)은 공개되어 있으므로 실제 주소, 화면, 계정과 인증 코드를 올리지 마세요.

## English

CompatTab passes the address of a website you choose to its Windows app on the same PC so that the app can open it. Nothing is sent to a server run by the developer. CompatTab has no accounts, advertising or usage analytics.

### Information CompatTab handles

- **Website address.** Used when you click the CompatTab button or type an address. This is the full address, including its path, query and fragment, so any personal information or sign-in code inside it is passed along too. The Windows viewer uses it in memory until the session ends. CompatTab does not write it to a file or extension storage. During a session, the toolbar shows the site's origin and the tab title shows its host name. When mode switching is available (1.2.0 or later), the extension keeps the starting address in memory until cancellation or session end so it can send it to a new viewer when you confirm a mode change.
- **Viewer controls.** The extension sends the Windows app the tab's display dimensions, toolbar height, tab visibility, and navigation, pop-up and window requests. The app returns its version, available modes, actual document mode and display status.
- **Java (1.2.0)** The Windows viewer checks applet-related tags and attributes in its document. When detected, it checks the 32-bit Java plug-in registration and file locally. Only a status is returned to the extension.
- **Current site.** When the extension and the Windows app are both 1.1.5 or later, the app tells the extension the protocol, host and port of the main page so the tab can show the current site. It does not send the full address, path or query of pages you move to, or any pop-up address. The extension keeps this in memory only until the session ends.
- **Site approval.** When both are 1.1.5 or later, the Windows app asks before a link or script opens another HTTPS site you have not yet approved. Switching from HTTP to HTTPS on the same host using the default ports needs no prompt. Your approval stays in that viewer's memory and is not saved to a file.
- **First confirmation.** The extension stores only the value `1` under `confirmed.v1` in its local storage (localStorage). Extensions 1.3.0 and 1.4.0 save this flag only after it successfully sends the `open` message to the Windows app for the selected IE mode. A failed or cancelled mode check creates no flag. Versions 1.2.0 and 1.2.1 save it when you click **Open with CompatTab**. The flag lets you open private IPv4 addresses directly. It contains no website address, time or user identifier and is not sent anywhere. Removing the extension from Chrome deletes it.

Checking whether the Windows app is installed and compatible sends only the extension's display language and no address. After that check, CompatTab shows how the address is used next to the **Open with CompatTab** button. You must click that button to send the first address. Once the confirmation is saved, private IPv4 addresses are passed when you click the extension button. Other addresses are passed only when you click **Open with CompatTab** each time. CompatTab does not read or transfer Chrome cookies, passwords, browsing history, form entries or page content.

### Site details and tab controls in extension 1.4.0

- The extension writes to the local clipboard using `navigator.clipboard.writeText` only when you click **Copy site address**. It copies only the main page's last confirmed origin (protocol, host and port) reported by the connected Windows app. It excludes credentials, paths, queries, fragments and pop-up addresses. The extension never reads the clipboard or requests clipboard permissions. Your operating system may retain or sync copied text depending on your settings.
- **Enter an address in a new tab** opens a blank viewer tab with no address or other input carried over. The extension makes no website request and stores no additional record for either action.
- **Return to tab** brings the same viewer back from a separate window to its original tab. The extension does not resend the address or read form entries. Windows app versions 1.2.0, 1.2.1 and 1.3.0 remain supported. Returning to the tab requires both the extension and the Windows app to be 1.3.0 or later.

### Permissions

- **activeTab** — reads the address of the current tab when you click the button.
- **nativeMessaging** — communicates with the CompatTab Windows app installed on the same PC.

### Websites, Windows and ActiveX

The Windows IE components connect to the website. The site receives normal connection information such as your IP address. Websites, Windows, ActiveX controls and network administrators may keep their own cookies, cache and access records. Removing CompatTab does not erase them.

A site you move to also receives anything the previous page sends in the address or a form. A redirect may reach another server before CompatTab can check or stop it. Site approval does not limit connections made by page resources or ActiveX controls.

### Items stored on your PC

- Program files and the connection manifest in `%LOCALAPPDATA%\Programs\CompatTab`
- The current-user registry key `HKCU\…\Chrome\NativeMessagingHosts\org.compattab.viewer`
- Additional host registrations and IE settings by mode (1.2.0) — `org.compattab.viewer.ie7` … `org.compattab.viewer.ie11`, `FEATURE_BROWSER_EMULATION` / `CompatTabIE7.exe` … `CompatTabIE11.exe`
- The current-user key `HKCU\…\Windows\CurrentVersion\Uninstall\CompatTab`, which lists the app in Windows Settings
- If you select the IE11 option, a `CompatTab.exe` value under the current-user `FEATURE_BROWSER_EMULATION` key

Removing the app from Windows Settings or with its installer deletes the items that installer created. It does not change Windows security zones or ActiveX policies.

### Downloads and updates

CompatTab does not check a remote server for new versions. Chrome updates an extension installed from the Chrome Web Store. If you click to download the installer, the website hosting the file receives normal connection information such as your IP address.

### Sharing and limited use

Information is not sold or used for advertising or credit decisions. The use of information received through Chrome extension APIs will adhere to the Chrome Web Store User Data Policy, including the Limited Use requirements. Use the project support link above for general questions.

## 日本語

CompatTab は、ユーザーが選んだウェブサイトを開くため、そのアドレスを同じ PC 上の Windows 連携アプリに渡します。開発者が運営するサーバーに情報を送ることはありません。アカウント、広告、利用状況の分析機能もありません。

### 取り扱う情報

- **ウェブサイトのアドレス。** CompatTab ボタンをクリックしたとき、またはアドレスを入力したときに使用します。パス、クエリ、フラグメントを含む完全なアドレスのため、その中に個人情報や認証コードがあれば一緒に渡されます。Windows ビューアはセッションが終わるまでメモリ内で使用します。CompatTab がファイルや拡張機能のストレージに記録することはありません。セッション中は、ツールバーにサイトのオリジン、タブのタイトルにホスト名が表示されます。1.2.0 以降の拡張機能は、モードを切り替えられる場合に最初のアドレスをキャンセルまたはセッション終了までメモリにのみ保持し、モード変更の確認後に新しいビューアに渡します。
- **ビューアの制御情報。** タブの表示領域のサイズ、ツールバーの高さ、タブの表示状態、移動、ポップアップ、ウィンドウ操作の要求を Windows アプリに渡します。アプリはバージョン、利用可能なモード、実際のドキュメントモード、表示状態を拡張機能に返します。
- **Java (1.2.0)** Windows ビューアが文書のアプレット関連タグと属性を確認します。検出時にこの PC の 32 ビット版 Java プラグインの登録とファイルの有無を調べ、状態だけを拡張機能に返します。
- **現在のサイト。** 拡張機能と Windows アプリの両方が 1.1.5 以降の場合、アプリは現在のサイトを表示するため、メインページのプロトコル、ホスト、ポートを拡張機能に伝えます。移動先の完全なアドレス、パス、クエリ、ポップアップのアドレスは送りません。拡張機能はこの情報をセッションが終わるまでメモリにのみ保持します。
- **サイトの許可。** 両方が 1.1.5 以降の場合、リンクやスクリプトがまだ許可していない別の HTTPS サイトを開く前に、Windows アプリが確認します。同じホストで標準ポートを使って HTTP から HTTPS に切り替わる場合は確認しません。許可の記録はそのビューアのメモリにのみ保持され、ファイルには保存されません。
- **初回の確認。** 拡張機能はローカルストレージ（localStorage）に `confirmed.v1` という名前で値 `1` だけを保存します。拡張機能 1.3.0 と 1.4.0 は、選択した IE モードに対応する Windows 連携アプリに `open` メッセージを正常に送信した後にだけ記録します。モードの確認に失敗した場合やキャンセルした場合は記録されません。1.2.0 と 1.2.1 では、**CompatTab で開く**をクリックしたときに保存します。この記録は、以後プライベート IPv4 アドレスを直接開くために使用します。ウェブサイトのアドレス、日時、ユーザーを識別する情報は含まれず、外部に送信することもありません。Chrome から拡張機能を削除すると消去されます。

Windows アプリのインストール状況とバージョンを確認するときは、拡張機能の表示言語だけを送り、アドレスは送信しません。確認が終わると、アドレスの取り扱いに関する説明と**CompatTab で開く**ボタンを表示します。最初のアドレスを渡すには、このボタンをクリックする必要があります。初回の確認が記録されると、プライベート IPv4 アドレスは拡張機能のボタンをクリックした時点で渡され、その他のアドレスは毎回**CompatTab で開く**をクリックしたときに渡されます。Chrome の Cookie、パスワード、閲覧履歴、フォームの入力内容、ページの内容を読み取ったり移したりすることはありません。

### 拡張機能 1.4.0 のサイト情報とタブ操作

- **サイトのアドレスをコピー**をクリックしたときだけ、拡張機能は `navigator.clipboard.writeText` でこの PC のクリップボードに書き込みます。コピーするのは、接続中の Windows 連携アプリからの通知で最後に確認できたメインページのオリジン（プロトコル、ホスト、ポート）だけです。ログイン情報、パス、クエリ、フラグメント、ポップアップのアドレスは含みません。クリップボードの読み取りや権限の要求は行いません。OS の設定によっては、コピーした内容が保存または同期されることがあります。
- **新しいタブでアドレスを入力**をクリックすると、アドレスや入力内容を引き継がずに空のビューアが開きます。コピーや空のタブを開く操作で、拡張機能がウェブサイトにリクエストを送ったり、新たな記録を残したりすることはありません。
- **このタブに戻す**をクリックすると、別ウィンドウに切り離したビューアが元のタブに戻ります。拡張機能がアドレスを再送したり、フォームの入力内容を読み取ったりすることはありません。Windows 連携アプリ 1.2.0、1.2.1、1.3.0 も引き続き使えますが、この機能には拡張機能と連携アプリの両方で 1.3.0 以降が必要です。

### 権限

- **activeTab** — ボタンをクリックしたときに、現在のタブのアドレスを確認します。
- **nativeMessaging** — 同じ PC にインストールされた CompatTab の Windows アプリと通信します。

### ウェブサイト、Windows、ActiveX

ウェブサイトへの接続は Windows の IE コンポーネントが行います。サイトは IP アドレスなどの一般的な接続情報を受け取ります。サイト、Windows、ActiveX コントロール、ネットワーク管理者が、Cookie、キャッシュ、アクセス記録を独自に保持する場合があります。CompatTab を削除しても、これらは消去されません。

移動先のサイトは、前のページがアドレスやフォームで送る内容も受け取ります。リダイレクトは、CompatTab が確認または停止する前に別のサーバーへ接続することがあります。サイトの許可は、ページのリソースや ActiveX コントロールの通信を制限しません。

### PC に保存される項目

- `%LOCALAPPDATA%\Programs\CompatTab` 内のプログラムファイルと接続用の登録ファイル
- 現在のユーザーのレジストリキー `HKCU\…\Chrome\NativeMessagingHosts\org.compattab.viewer`
- モード別のホスト登録と IE 設定 (1.2.0) — `org.compattab.viewer.ie7` … `org.compattab.viewer.ie11`, `FEATURE_BROWSER_EMULATION` / `CompatTabIE7.exe` … `CompatTabIE11.exe`
- Windows の設定のアプリ一覧に表示するための現在のユーザーのキー `HKCU\…\Windows\CurrentVersion\Uninstall\CompatTab`
- IE11 オプションを選択した場合、現在のユーザーの `FEATURE_BROWSER_EMULATION` キーにある `CompatTab.exe` の値

Windows の設定またはインストーラーからアプリを削除すると、そのインストーラーが作成した項目が削除されます。Windows のセキュリティゾーンや ActiveX のポリシーは変更しません。

### ダウンロードと更新

CompatTab は、リモートサーバーで新しいバージョンを確認しません。Chrome ウェブストアからインストールした拡張機能は Chrome が更新します。インストーラーのダウンロードをクリックすると、ファイルを提供するウェブサイトが IP アドレスなどの一般的な接続情報を受け取ります。

### 共有と利用の制限

情報を販売したり、広告や信用評価に使用したりすることはありません。情報の利用は、限定的使用の要件を含む Chrome ウェブストアのユーザーデータに関するポリシーに従います。お問い合わせには上の公開サポートリンクをご利用ください。個人情報や認証情報を掲載しないでください。

## 简体中文

为了打开您选择的网站，CompatTab 会将网址传给同一台电脑上的 Windows 配套应用。CompatTab 不会向开发者运营的服务器发送任何信息，也没有账号、广告或使用情况分析功能。

### 处理的信息

- **网址。** 在您点击 CompatTab 按钮或手动输入地址时使用。传送的是包含路径、查询参数和片段的完整网址，因此其中如有个人信息或登录验证码，也会一并传送。Windows 查看器则在会话结束前于内存中使用。CompatTab 不会将网址写入文件或扩展程序存储空间。会话期间，工具栏会显示网站的源，标签页标题会显示主机名。从 1.2.0 版起，支持切换模式时，扩展程序仅在内存中保留原始网址，直到取消或会话结束。确认切换模式后会将该网址传给新查看器。
- **查看器控制信息。** 扩展程序会向 Windows 应用传送标签页显示区域的大小、工具栏高度、标签页是否可见，以及导航、弹出窗口和窗口操作请求。应用会返回版本、可用模式、实际文档模式和显示状态。
- **Java (1.2.0)** Windows 查看器检查文档中与 Java 小程序相关的标记和属性。检测到小程序时，在本机检查 32 位插件注册信息和文件，仅向扩展程序返回状态。
- **当前网站。** 扩展程序和 Windows 应用均为 1.1.5 或更高版本时，应用会将主页面的协议、主机和端口告知扩展程序，用于显示当前网站。不会发送所前往页面的完整网址、路径、查询参数或弹出窗口的网址。扩展程序仅在会话结束前将此信息保存在内存中。
- **网站授权。** 两者均为 1.1.5 或更高版本时，链接或脚本打开尚未获准访问的其他 HTTPS 网站之前，Windows 应用会询问您。同一主机使用默认端口从 HTTP 切换到 HTTPS 时无需确认。授权记录只保存在该查看器的内存中，不会写入文件。
- **首次确认。** 扩展程序只在本地存储（localStorage）中以 `confirmed.v1` 为名保存值 `1`，用于以后直接打开私有 IPv4 地址。扩展程序 1.3.0 和 1.4.0 仅在向所选 IE 模式对应的 Windows 配套应用成功发送 `open` 消息后才会保存此记录。模式检查失败或取消时不会新增记录。1.2.0 和 1.2.1 版在您点击**使用 CompatTab 打开**时保存此记录。其中不包含网址、时间或用户标识信息，也不会发送到任何地方。从 Chrome 中移除扩展程序时会一并删除。

检查 Windows 应用是否已安装及其版本时，只会发送扩展程序的显示语言，不会发送网址。检查完成后，CompatTab 会同时显示网址使用说明和**使用 CompatTab 打开**按钮。首次使用时，只有点击该按钮才会传送网址。保存首次确认记录后，点击扩展程序按钮即会传送私有 IPv4 地址，其他地址则每次都要点击**使用 CompatTab 打开**后才会传送。CompatTab 不会读取或转移 Chrome 的 Cookie、密码、浏览记录、表单内容或网页内容。

### 扩展程序 1.4.0 的网站详情和标签页操作

- 只有点击**复制网站地址**时，扩展程序才会使用 `navigator.clipboard.writeText` 将最近确认的主页面的源（协议、主机和端口）写入本机剪贴板。扩展程序根据已连接的 Windows 配套应用提供的信息确认该来源。复制内容不包含登录凭据、路径、查询参数、片段或弹出窗口的网址。扩展程序不会读取剪贴板或请求剪贴板权限。操作系统可能会根据您的设置保留或同步复制的内容。
- 点击**在新标签页中输入网址**会打开空白查看器，不会带入网址或其他输入内容。复制地址和打开空白标签页都不会向网站发送请求，也不会在扩展程序中新增记录。
- 点击**移回此标签页**会将独立窗口中的同一查看器移回原标签页。扩展程序不会重新发送网址或读取表单内容。您仍可使用 Windows 配套应用 1.2.0、1.2.1 和 1.3.0，但此功能要求扩展程序和配套应用均为 1.3.0 或更高版本。

### 权限

- **activeTab** — 在您点击按钮时读取当前标签页的网址。
- **nativeMessaging** — 与安装在同一台电脑上的 CompatTab Windows 应用通信。

### 网站、Windows 和 ActiveX

网站连接由 Windows 的 IE 组件完成。网站会收到 IP 地址等常规连接信息。网站、Windows、ActiveX 控件和网络管理员可能会各自保存 Cookie、缓存和访问记录。移除 CompatTab 不会清除这些信息。

您前往的网站还会收到上一页面通过网址或表单发送的内容。重定向可能在 CompatTab 检查或停止之前就已连接其他服务器。网站授权不会限制页面资源或 ActiveX 控件的通信。

### 保存在电脑上的项目

- `%LOCALAPPDATA%\Programs\CompatTab` 中的程序文件和连接注册文件
- 当前用户注册表项 `HKCU\…\Chrome\NativeMessagingHosts\org.compattab.viewer`
- 各模式的主机注册项和 IE 设置 (1.2.0) — `org.compattab.viewer.ie7` … `org.compattab.viewer.ie11`, `FEATURE_BROWSER_EMULATION` / `CompatTabIE7.exe` … `CompatTabIE11.exe`
- 用于在 Windows 设置的应用列表中显示的当前用户注册表项 `HKCU\…\Windows\CurrentVersion\Uninstall\CompatTab`
- 如果选中 IE11 选项，还包括当前用户 `FEATURE_BROWSER_EMULATION` 项下的 `CompatTab.exe` 值

通过 Windows 设置或安装程序移除应用时，会删除该安装程序创建的项目。CompatTab 不会更改 Windows 安全区域或 ActiveX 策略。

### 下载和更新

CompatTab 不会通过远程服务器检查新版本。从 Chrome 应用商店安装的扩展程序由 Chrome 更新。如果您点击下载安装程序，提供该文件的网站会收到 IP 地址等常规连接信息。

### 共享与使用限制

我们不会出售相关信息，也不会将其用于广告或信用评估。信息的使用遵守 Chrome 应用商店用户数据政策，包括其中的有限使用要求。请通过上方公开的项目支持链接联系，请勿提交个人信息或凭据。

## 繁體中文

為了開啟您選擇的網站，CompatTab 會將網址傳給同一部電腦上的 Windows 配套應用程式。CompatTab 不會將任何資訊傳送到開發者營運的伺服器，也沒有帳號、廣告或使用情況分析功能。

### 處理的資訊

- **網址。** 在您按一下 CompatTab 按鈕或自行輸入網址時使用。傳送的是包含路徑、查詢參數和片段的完整網址，因此其中如有個人資訊或登入驗證碼，也會一併傳送。Windows 檢視器則會在工作階段結束前於記憶體中使用。CompatTab 不會將網址寫入檔案或擴充功能儲存空間。工作階段期間，工具列會顯示網站來源，分頁標題會顯示主機名稱。從 1.2.0 版起，支援切換模式時，擴充功能只在記憶體中保留原始網址，直到取消或工作階段結束。確認切換模式後會將該網址交給新檢視器。
- **檢視器控制資訊。** 擴充功能會向 Windows 應用程式傳送分頁顯示區域的大小、工具列高度、分頁是否可見，以及瀏覽、彈出式視窗和視窗操作要求。應用程式會傳回版本、可用模式、實際文件模式和顯示狀態。
- **Java (1.2.0)** Windows 檢視器會檢查文件中與 Java 小程式有關的標記和屬性。偵測到時會在本機檢查 32 位元外掛程式的登錄和檔案，只向擴充功能傳回狀態。
- **目前網站。** 擴充功能和 Windows 應用程式都是 1.1.5 以上版本時，應用程式會將主頁面的通訊協定、主機和連接埠告知擴充功能，用於顯示目前網站。不會傳送所前往頁面的完整網址、路徑、查詢參數或彈出式視窗的網址。擴充功能只會在工作階段結束前將此資訊保留在記憶體中。
- **網站授權。** 兩者都是 1.1.5 以上版本時，連結或指令碼開啟尚未獲准瀏覽的其他 HTTPS 網站之前，Windows 應用程式會詢問您。同一主機使用預設連接埠從 HTTP 切換至 HTTPS 時無須確認。授權紀錄只保留在該檢視器的記憶體中，不會寫入檔案。
- **首次確認。** 擴充功能只在本機儲存空間（localStorage）中以 `confirmed.v1` 為名儲存值 `1`，用於之後直接開啟私人 IPv4 位址。擴充功能 1.3.0 和 1.4.0 只有在成功將 `open` 訊息傳送至所選 IE 模式對應的 Windows 配套應用程式後，才會儲存這筆紀錄。模式檢查失敗或取消時不會新增紀錄。1.2.0 和 1.2.1 版會在您按一下**使用 CompatTab 開啟**時儲存這筆紀錄。其中不包含網址、時間或使用者識別資訊，也不會傳送到任何地方。從 Chrome 移除擴充功能時會一併刪除。

檢查 Windows 應用程式是否已安裝及其版本時，只會傳送擴充功能的顯示語言，不會傳送網址。檢查完成後，CompatTab 會同時顯示網址使用說明和**使用 CompatTab 開啟**按鈕。第一次使用時，只有按下該按鈕才會傳送網址。儲存首次確認紀錄後，按一下擴充功能按鈕即會傳送私人 IPv4 位址，其他網址則每次都要按下**使用 CompatTab 開啟**後才會傳送。CompatTab 不會讀取或轉移 Chrome 的 Cookie、密碼、瀏覽紀錄、表單內容或網頁內容。

### 擴充功能 1.4.0 的網站詳細資料與分頁操作

- 只有按一下**複製網站位址**時，擴充功能才會使用 `navigator.clipboard.writeText` 將最近確認的主頁面來源（通訊協定、主機和連接埠）寫入本機剪貼簿。擴充功能會根據已連線的 Windows 配套應用程式提供的資訊確認來源。複製的內容不包含登入憑證、路徑、查詢參數、片段或彈出式視窗的網址。擴充功能不會讀取剪貼簿或要求剪貼簿權限。作業系統可能會依您的設定保留或同步複製的內容。
- 按一下**在新分頁輸入網址**會開啟空白檢視器，不會帶入網址或其他輸入內容。複製位址和開啟空白分頁都不會向網站傳送要求，也不會在擴充功能中新增紀錄。
- 按一下**移回這個分頁**會將獨立視窗中的同一個檢視器移回原本的分頁。擴充功能不會重新傳送網址或讀取表單內容。您仍可使用 Windows 配套應用程式 1.2.0、1.2.1 和 1.3.0，但此功能需要擴充功能和配套應用程式皆為 1.3.0 以上版本。

### 權限

- **activeTab** — 在您按一下按鈕時讀取目前分頁的網址。
- **nativeMessaging** — 與安裝在同一部電腦上的 CompatTab Windows 應用程式通訊。

### 網站、Windows 和 ActiveX

網站連線由 Windows 的 IE 元件執行。網站會收到 IP 位址等一般連線資訊。網站、Windows、ActiveX 控制項和網路管理員可能會各自保留 Cookie、快取和存取紀錄。移除 CompatTab 不會清除這些資訊。

您前往的網站還會收到上一個頁面透過網址或表單傳送的內容。重新導向可能在 CompatTab 檢查或停止之前就已連線至其他伺服器。網站授權不會限制頁面資源或 ActiveX 控制項的通訊。

### 儲存在電腦上的項目

- `%LOCALAPPDATA%\Programs\CompatTab` 中的程式檔案和連線登錄檔案
- 目前使用者的登錄機碼 `HKCU\…\Chrome\NativeMessagingHosts\org.compattab.viewer`
- 各模式的主機登錄與 IE 設定 (1.2.0) — `org.compattab.viewer.ie7` … `org.compattab.viewer.ie11`, `FEATURE_BROWSER_EMULATION` / `CompatTabIE7.exe` … `CompatTabIE11.exe`
- 用於在 Windows 設定的應用程式清單中顯示的目前使用者登錄機碼 `HKCU\…\Windows\CurrentVersion\Uninstall\CompatTab`
- 如果勾選 IE11 選項，還包括目前使用者 `FEATURE_BROWSER_EMULATION` 機碼下的 `CompatTab.exe` 值

透過 Windows 設定或安裝程式移除應用程式時，會刪除該安裝程式建立的項目。CompatTab 不會變更 Windows 安全性區域或 ActiveX 原則。

### 下載和更新

CompatTab 不會透過遠端伺服器檢查新版本。從 Chrome 線上應用程式商店安裝的擴充功能由 Chrome 更新。如果您按一下下載安裝程式，提供該檔案的網站會收到 IP 位址等一般連線資訊。

### 分享與使用限制

我們不會販售相關資訊，也不會將其用於廣告或信用評估。資訊的使用遵守 Chrome 線上應用程式商店使用者資料政策，包括其中的有限使用規定。請透過上方公開的專案支援連結聯絡，請勿提交個人資訊或憑證。
