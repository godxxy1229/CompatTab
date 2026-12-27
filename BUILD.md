# Building CompatTab

This source builds the **Chrome extension 1.4.0** and **Windows app 1.4.0**. See the [installation guide](docs/guide/en.md#install) and [v1.4.0 release page](https://github.com/godxxy1229/CompatTab/releases/tag/v1.4.0).

Windows app versions 1.2.0, 1.2.1 and 1.3.0 remain compatible. The minimum app version is 1.1.0. **Return to tab** requires version 1.3.0 or later of both the extension and the Windows app. The extension still uses only `activeTab` and `nativeMessaging`.

Use Windows with the IE WebBrowser components, .NET Framework 4.8 and its 32-bit C# 5 compiler, PowerShell, and Node.js 20 or newer. The extension and Windows program use no npm runtime dependencies.

## Document modes and Java

Version 1.2.0 introduced optional `profile` and `modes` fields in the native greeting. Profile 0 keeps the installation setting for `CompatTab.exe`. Each numbered mode has a separate native host and executable name. All six files use the same embedded viewer bytes, extension ID and protocol. The installer uses `tools/ModeProfiles.cs` for IE7 through IE11. Only installed profiles with matching emulation settings are offered. During navigation the viewer reports the actual document mode, which can follow a site's own compatibility directive. A mode switch requires a fresh connection and opens the initial address after confirmation. A failed handshake leaves the current session open. Existing apps without these fields continue to use the original connection.

On document completion the Windows viewer looks for Java applet markup in the document and accessible frames, with bounded traversal. It checks the local x86 plug-in registration only when needed. The optional `java` state field is null, `missing`, `unknown` or `registered`. A registration cannot establish that an applet ran. Late additions to a page can go undetected. The build ships no Java runtime or applet.

Both sides use protocol 1. The app offers `navigation: 1` in its greeting. The extension echoes it in the open message only if offered. This enables HTTP to HTTPS on the same host, approval of other HTTPS sites and the current site display. If either side is 1.1.4 or older, the original same-origin rules apply. Permission to visit another site can only be given in the Windows dialog.

For full screen, the app reports `supportsFullscreen` and `fullscreen` in its state messages. The extension shows the button in the tab only when the app supports it, then sends a `fullscreen` command. The button needs version 1.1.5 or later on both sides because older apps reject that command. The app handles F11 and Esc while the viewer has focus. From 1.1.6, the app shows its exit button at the top center, hides it after 2 seconds and shows it again when the pointer moves there. This needs no extension change, and 1.1.5 remains compatible. Full screen adds no permissions.

Run `tools\Icons.ps1` to regenerate the extension icon sizes. The Windows build embeds the same artwork. Installer UI changes require a new Windows build.

## Local build

Run from the repository root in PowerShell. Use a separate working copy for builds and tests that write to `bin` or `dist`. Keep your everyday installation and browser profile unchanged.

```powershell
.\Build.ps1
.\tests\Offline.ps1
.\tests\Prompt.ps1
.\tests\Engine.ps1
.\tests\Modes.ps1
.\tests\Java.ps1
.\tests\Installer.ps1
```

Run `.\tests\Engine.ps1 -Fullscreen` for an optional visible test. It checks F11, Esc, tab switching, maximized window restoration and whether returning from a separate window preserves the document and unsaved form input. A second process stands in for Chrome so the test can check that the viewer returns above the browser and below other windows. Leave the test windows unobstructed. It uses a local page and does not access your Chrome profile.

On an isolated Windows test desktop, `node tests/host.cjs` exercises the built viewer over native messaging with a local page. It checks startup and disconnects, including a burst of messages and a page that is still loading. Run `.\tests\Engine.ps1 -Fullscreen -Stress` there to repeat 100 returns and 200 full screen cycles. The test logs Windows resource counts and checks the document and draft text on every return.

The default build puts the unsigned viewer and installer in `bin`. The installer embeds the viewer and installs it for the current user. Only run a build you made from trusted source.

### Offline demo

Run `.\Package.ps1 -Preview` on its own to create `dist\CompatTab-Preview-1.4.0\CompatTab-Preview.html`, source and preview extension ZIPs, and `SHA256SUMS-preview.txt`. This replaces only the preview files. It does not build or install the Windows app.

Open the HTML file directly. No server, extension or Windows app is needed. The demo shows the extension interface with a sample order page. Site visits, setup, clipboard writes and window changes are simulated. The demo is excluded from the extension and Windows app. To check it with Playwright, run `node tests/preview.cjs` after packaging.

### Test the source extension

Use a clean Windows test account and a disposable Chrome profile. In Developer mode, choose **Load unpacked** and select the source `extension` directory or the extracted `CompatTab-Extension-1.4.0-preview.zip` folder. Both keep the original extension ID and `download:""` in `config.js`, so setup shows no installer link. Only one copy with that ID can be active in a profile.

For a local test page, run the following command from the repository root.

```powershell
node tests/demo.cjs
```

Open the printed local address in Chrome and click CompatTab. Keep any existing installation. If the test account has no companion, run `bin\CompatTab-Setup.exe` from the local build, click **Install** once and return to the waiting tab. **Options** shows the installation folder and IE11 default. Setup preserves user-managed values. Click **Open with CompatTab** only for sites you trust.

The page shows the document mode and lets you test MSXML, navigation and a pop-up. Keep security policies unchanged if a control is blocked.

With both components at 1.4.0, choose **Separate window**, type `sample` in **Test text (local only)** and click **Return to tab** in the original CompatTab tab. Check that the text remains. Moving the tab to another Chrome window disables return for that session. **Show window** still works. Windows apps 1.2.0 and 1.2.1 offer only **Show window** when detached. Press Ctrl+C to stop the local server.

## Browser tests

The optional UI and integration tests need Playwright and a matching Chromium build with unpacked extension support. Install these in your test environment or point NODE_PATH to an existing installation. Set COMPATTAB_TEST_CHROME if the browser is outside Playwright's default location.

```powershell
npm install --no-save --package-lock=false playwright
npx playwright install chromium
node tests/ui.cjs
```

For layout changes, run `node tests/ui.cjs --layouts` separately. It checks twelve screens in five languages at 20 widths with dark mode, forced colors, enlarged text and their combination. It reports clipping, overflow and overlapping controls. The font sizes are simulated in the test page.

Use `node tests/ui.cjs --study` for the compact layout measurements. It writes the measured geometry and counts of header reads and layout messages to `bin/screenshots/study/results.json` by default. These counts do not measure CPU load or video frame rate.


Use `node tests/chrome.cjs . --move` separately to move the live tab to another Chrome window and check that the viewer detaches without reloading. Returning to the old window must stay unavailable.
- Offline tests check addresses, messages, permissions, versions, command ordering, window placement, profile copies and launcher layouts. Installer tests check rollback, keyboard navigation and small screens using private registry hives and a dummy payload under `bin\setup-tests`. The optional `-Shots` switch captures setup previews there.
- Prompt tests check the default answer and five localized layouts without opening a window. Engine tests exercise hidden Windows WebBrowser controls against two loopback ports. They check frames, pop-ups, form submission, an unapproved redirect and recovery. They do not establish a TLS connection or log in. Windows may retain local fixture URLs in its browsing data.
- Modes tests run six x86 viewers concurrently with private per-process registry hives. A loopback page checks document modes, site overrides, and MSXML. Java tests use inert documents and simulated registrations, plus a read-only check of the installed plug-in. To test execution separately, use a trusted, signed sandbox applet on a controlled test machine with a compatible 32-bit Java 8 browser plug-in. Keep normal security prompts and policies in force. Never package the runtime, signing credentials or a signed test applet with the project.
- UI tests run headlessly with simulated Chrome APIs, companion messages and clipboard writes. They check that first-use confirmation is saved only after the extension sends the open request. They also cover draft recovery, copying only the confirmed origin, blank tabs, keyboard focus and returning to the tab. Screenshots for five locales go to `bin\screenshots` unless you set `COMPATTAB_TEST_SHOTS` to another folder. These tests do not verify ActiveX.
- Optional `.\tests\StoreShots.ps1` creates three 1280×800 images per locale under `dist\CompatTab-Screens-<version>`. The viewer image combines the headless extension header with a test page rendered by the Windows IE control using a process-local loopback proxy. The other images show confirmation and setup with the store package's download link. Check the contact sheet and compare with the installed build before submission. Only the three PNGs in each locale folder are store assets.

### Tests with the Windows app

Use a clean Windows test account. These tests open a visible browser with a temporary profile and use local test pages.

- **Windows app 1.4.0 already installed in the test account** — Run `node tests/chrome.cjs . --require-attach`. It checks the current site, actual document mode and a blank viewer tab. It fails if **Return to tab** is missing or returning reloads the page. The installation stays in place. Use `node tests/chrome.cjs .` to allow a companion without that button.
- **No existing installation** — `.\tests\Integration.ps1` temporarily installs the companion, registers the native hosts, sets IE11 mode and runs the browser tests. It refuses to replace an existing installation and attempts to remove its test installation on exit.

The browser tests also check MSXML activation, pop-up consent, navigation and tab visibility. On a machine without a 32-bit Java plug-in, add `--java-missing` to the `chrome.cjs` command to check the notice and its removal on navigation. The test serves an empty object tag with no applet code.

Run `node tests/chrome.cjs . --require-attach --fullscreen` to test full screen for at least ten seconds before detaching and again after returning. The test checks that the same local document keeps sending requests during and after each cycle. Test live video separately on a device you trust.

Add `--idle` with the 1.4.0 extension to check an empty address tab. After 30 seconds in the background it should release the Windows app. When selected again it should reconnect without sending a URL. Chrome can delay background timers.

## Packaging and signing

```powershell
.\Package.ps1 -StoreOnly
.\Package.ps1
```

The first command produces just the web store ZIP. The second also rebuilds the Windows binaries without a signature, creates a source ZIP and writes development checksums. Avoid running either unsigned build command over a signed build you still need. The source ZIP contains no binaries or signing material.

The store ZIP has a root manifest, omits the development key and links to the [Windows app 1.4.0 installer](https://github.com/godxxy1229/CompatTab/releases/download/v1.4.0/CompatTab-Setup.exe). The extension never fetches or runs it automatically. Wait for live testing and owner approval before release. Verify the installer at that exact URL before submitting the extension. Keep original ZIPs for each draft version.

`tools/release.cjs` checks the ID from the public key against `bhekndcladimmpioiinnpjlcofeoeiio`. Both Windows executables use the generated `bin/ReleaseInfo.cs`. The installer permits only that origin in its native messaging manifest. For a fork, register your own item, replace the public key, expected ID, host name, Windows paths, publisher checks and download link before distributing anything. Never store a signing private key or token PIN here.

Release maintainers need the Windows SDK and the approved certificate in the Personal store of the current user. The SHA-256 fingerprint in `tools/Signing.ps1` identifies the certificate. Verify any replacement independently before changing that fingerprint at renewal. The signed build reads the Windows publisher name from the certificate. After the unsigned tests pass, run the following steps.

```powershell
.\Build.ps1 -Sign
.\tests\Integration.ps1 -Signed
.\Package.ps1 -UseSigned
```

SignTool signs the viewer first using SHA-256 and an RFC 3161 timestamp. The build verifies it, embeds it and signs the installer. Enter any token PIN directly into the Windows prompt. After the signed integration test, package the same binaries without rebuilding. Check the installer hash against `dist/SHA256SUMS.txt` after download. The release scripts never upload, publish or submit for review.

| Silent option | Effect |
| --- | --- |
| `--install` | Install or update with IE11 mode |
| `--install-auto` | Install or update using the Windows default, preserving any user-managed value |
| `--uninstall` | Remove the current user's copy |
| `--help` | Show options and exit codes on standard output |

Exit codes are 0 success, 1 failure, 2 invalid arguments, 3 conflicting registration, 4 damaged package, 5 incomplete rollback, 6 newer version present, 7 app in use and 8 setup busy. Save work and close viewer tabs before maintenance. If the installed copy removes itself, a renamed copy can remain in the user's temporary folder until the next successful setup. Interrupted rollback backups are left intact.

## 한국어 빠른 안내

- 확장 프로그램과 Windows 연결 프로그램은 모두 1.4.0입니다. 이전 연결 프로그램 1.2.0, 1.2.1, 1.3.0도 사용할 수 있습니다. **이 탭으로 가져오기**는 양쪽 모두 1.3.0 이상이어야 합니다.
- `.\Package.ps1 -Preview`로 만든 [오프라인 데모](#offline-demo)는 `CompatTab-Preview.html`을 직접 열어 사용합니다. 설치와 탭 복귀는 모의 동작입니다.
- [소스 확장 프로그램 테스트](#test-the-source-extension)는 별도 Windows 테스트 계정과 임시 Chrome 프로필에서 진행하세요. 원본 `extension` 폴더와 미리 보기 ZIP에는 설치 파일 다운로드 링크가 없습니다.
- `node tests/ui.cjs`는 실제 앱이나 클립보드를 사용하지 않고 다섯 언어의 확장 화면을 확인합니다.
- `node tests/ui.cjs --layouts`로 화면 12종을 너비 20가지에서 검사합니다. `--study`로 작은 창의 버튼 위치와 도구 모음의 높이 측정 횟수를 기록합니다.
- `node tests/demo.cjs`가 표시한 로컬 주소를 CompatTab으로 열면 문서 모드, ActiveX와 팝업을 확인할 수 있습니다. **별도 창**에서 입력한 내용이 **이 탭으로 가져오기** 후에도 남는지 확인하세요.
- 테스트 계정에 Windows 연결 프로그램 1.4.0이 설치되어 있으면 `node tests/chrome.cjs . --require-attach`로 설치를 유지한 채 탭 복귀를 확인하세요. `Integration.ps1`은 앱을 임시로 설치하고 제거하므로 앱이 없는 테스트 계정에서만 실행하세요.
- `--fullscreen`을 추가하면 별도 창으로 분리하기 전과 탭으로 복귀한 뒤 각각 10초 이상 전체 화면을 유지하고, 같은 로컬 페이지가 계속 응답하는지 확인합니다. 실제 영상 재생은 신뢰하는 장비에서 별도로 확인하세요.
- 배포 준비 순서는 [제출 체크리스트](docs/store/submission-checklist.ko.md)를 참고하세요.
