# Building CompatTab

This source builds version 1.2.1 of the extension and Windows companion. To install the signed release, follow the [user guide](docs/guide/en.md#install). The minimum compatible companion remains 1.1.0. Use Windows with the IE WebBrowser components, .NET Framework 4.8 and its 32-bit compiler, PowerShell, and Node.js 20 or newer. The extension and Windows program use no npm runtime dependencies.

### Document modes and Java

Version 1.2.0 adds optional `profile` and `modes` fields to the native greeting. Profile 0 keeps the installation setting for `CompatTab.exe`. Each numbered mode has a separate native host and executable name. All six files use the same embedded viewer bytes, extension ID and protocol. The installer uses `tools/ModeProfiles.cs` for IE7 through IE11. Only installed profiles with matching emulation settings are offered. During navigation the viewer reports the actual document mode, which can follow a site's own compatibility directive. A mode switch requires a fresh connection and opens the initial address after confirmation. A failed handshake leaves the current session open. Existing apps without these fields continue to use the original connection.

On document completion the Windows viewer looks for Java applet markup in the document and accessible frames, with bounded traversal. It checks the local x86 plug-in registration only when needed. The optional `java` state field is null, `missing`, `unknown` or `registered`. A registration cannot establish that an applet ran. Late additions to a page can go undetected. The build ships no Java runtime or applet.

Both sides use protocol 1. The app offers `navigation: 1` in its greeting. The extension echoes it in the open message only if offered. This enables HTTP to HTTPS on the same host, approval of other HTTPS sites and the current site display. If either side is 1.1.4 or older, the original same-origin rules apply. Permission to visit another site can only be given in the Windows dialog.

For full screen, the app reports `supportsFullscreen` and `fullscreen` in its state messages. The extension shows the button in the tab only when the app supports it, then sends a `fullscreen` command. The button needs version 1.1.5 or later on both sides because older apps reject that command. The app handles F11 and Esc while the viewer has focus. From 1.1.6, the app shows its exit button at the top center, hides it after 2 seconds and shows it again when the pointer moves there. This needs no extension change, and 1.1.5 remains compatible. Full screen adds no permissions.

Run `tools\Icons.ps1` to regenerate the extension icon sizes. The Windows build embeds the same artwork. Changes to the installer UI require a new signed Windows release before users see them.

## Local build

Run from the repository root in PowerShell.

```powershell
.\Build.ps1
.\tests\Offline.ps1
.\tests\Prompt.ps1
.\tests\Engine.ps1
.\tests\Modes.ps1
.\tests\Java.ps1
.\tests\Installer.ps1
```

Run `.\tests\Engine.ps1 -Fullscreen` for an optional visible test. It opens a local test page and checks the attached viewer, F11, Esc, tab switching and maximized window restoration. It does not use your Chrome profile or contact a device.

The output in `bin` includes a standalone viewer and a single per-user installer with that viewer embedded. A local build is unsigned. Only run a build you made from trusted source. Select **Install** or press Enter once. **Options** shows the installation folder and IE11 default for CompatTab.exe. A successful installation closes automatically unless a setting needs your attention. Existing user-managed values are preserved.

For local testing, use a clean Windows test account and a disposable Chrome profile. On the Chrome extensions page enable Developer mode, choose Load unpacked and select the repository's `extension` directory. Open a test page, click the action, run `bin\CompatTab-Setup.exe`, then return to the waiting tab. Click **Open with CompatTab** only for sites you trust. The source viewer has no download link. The public key in this directory produces the same extension ID as the Chrome Web Store item. A profile can use only one copy with that ID.

```powershell
node tests/demo.cjs
```

Open the printed loopback address. The example shows the document mode, a button to test the Windows XML control, navigation and a pop-up. Close the server with Ctrl+C. No camera or credentials are needed. Keep security policies unchanged even if a control is blocked.

## Browser tests

The optional UI and integration tests need Playwright and a matching Chromium build with unpacked extension support. Install these in your test environment or point NODE_PATH to an existing installation. Set COMPATTAB_TEST_CHROME if the browser is outside Playwright's default location.

```powershell
npm install --no-save --package-lock=false playwright
npx playwright install chromium
node tests/ui.cjs
.\tests\StoreShots.ps1
.\tests\Integration.ps1
```

- Offline tests check addressing, message parsing, permissions and version handling. Installer tests use private registry hive files and a dummy payload under `bin\setup-tests`. The optional `-Shots` switch captures setup previews there.
- Prompt tests check the default answer and five localized layouts without opening a window. Engine tests exercise hidden Windows WebBrowser controls against two loopback ports. They check frames, pop-ups, form submission, an unapproved redirect and recovery. They do not establish a TLS connection or log in. Windows may retain local fixture URLs in its browsing data.
- Modes tests run six x86 viewers concurrently with private per-process registry hives. A loopback page checks document modes, site overrides, and MSXML. Java tests use inert documents and simulated registrations, plus a read-only check of the installed plug-in. To test execution separately, use a trusted, signed sandbox applet on a controlled test machine with a compatible 32-bit Java 8 browser plug-in. Keep normal security prompts and policies in force. Never package the runtime, signing credentials or a signed test applet with the project.
- UI tests use a local fixture and simulated Chrome and host messages. Screenshots in `bin\screenshots` show the extension screens in five locales. They do not prove ActiveX support.
- StoreShots creates three 1280×800 images per locale under `dist\CompatTab-Screens-<version>`. The viewer image combines the headless extension header with a test page rendered by the Windows IE control using a process-local loopback proxy. The other images show confirmation and setup. Check the contact sheet and compare with the installed build before submission. Only the three PNGs in each locale folder are store assets.
- Integration tests temporarily install the real companion for the current user, set the IE11 value for CompatTab.exe and register the native host. They refuse to replace an existing installation and attempt removal in a finally block. Use a clean test account. The browser launches with a temporary profile. The loopback fixture checks actual document mode, MSXML activation, pop-up consent, navigation, tab visibility, detach and termination. The toolbar event handler is invoked in the extension worker by the test.
- If the matching companion is already installed, run `node tests/chrome.cjs .` to test it without changing the installation. On a machine without a 32-bit Java plug-in, add `--java-missing` to test the notice and its removal on navigation. This test serves an empty object tag with no applet code.
- After a failed run, close any test viewer and run the setup again to remove the test installation if necessary. Windows Settings can also remove CompatTab.

## Packaging and signing

```powershell
.\Package.ps1 -StoreOnly
.\Package.ps1
```

The first command produces just the web store ZIP. The second also rebuilds the Windows binaries without a signature, creates a source ZIP and writes development checksums. Avoid running either unsigned build command over a signed build you still need. The source ZIP contains no binaries or signing material.

The store ZIP has a root manifest, omits the development key, and includes a version-specific GitHub Releases link. The extension never fetches or executes an installer automatically. Release a verified installer at that exact URL before submitting the extension. Keep original ZIPs for each draft version.

`tools/release.cjs` checks the ID from the public key against `bhekndcladimmpioiinnpjlcofeoeiio`. Both Windows executables use the generated `bin/ReleaseInfo.cs`. The installer permits only that origin in its native messaging manifest. For a fork, register your own item, replace the public key, expected ID, host name, Windows paths, publisher checks and download link before distributing anything. Never store a signing private key or token PIN here.

Release maintainers need the Windows SDK and the approved certificate in the Personal store of the current user. The SHA-256 fingerprint in `tools/Signing.ps1` identifies the certificate. Verify any replacement independently before changing that fingerprint at renewal. The signed build reads the Windows publisher name from the certificate. After the unsigned tests pass, run the following steps.

```powershell
.\Build.ps1 -Sign
.\tests\Integration.ps1 -Signed
.\Package.ps1 -UseSigned
```

SignTool signs the viewer first using SHA-256 and a GlobalSign RFC 3161 timestamp. The build verifies it, embeds it and signs the installer. Enter any token PIN directly into the Windows prompt. After the signed integration test, package the same binaries without rebuilding. Check the installer hash against `dist/SHA256SUMS.txt` after download. The release scripts never upload, publish or submit for review.

| Silent option | Effect |
| --- | --- |
| `--install` | Install or update with IE11 mode |
| `--install-auto` | Install or update using the Windows default, preserving any user-managed value |
| `--uninstall` | Remove the current user's copy |
| `--help` | Show options and exit codes on standard output |

Exit codes are 0 success, 1 failure, 2 invalid arguments, 3 conflicting registration, 4 damaged package, 5 incomplete rollback, 6 newer version present, 7 app in use and 8 setup busy. Save work and close viewer tabs before maintenance. If the installed copy removes itself, a renamed copy can remain in the user's temporary folder until the next successful setup. Interrupted rollback backups are left intact.

## 한국어 빠른 안내

- 로컬 빌드는 위의 명령으로 만듭니다. 격리된 시험 프로필에서 `extension` 폴더를 불러오고, 직접 빌드한 `bin\CompatTab-Setup.exe`를 실행하세요.
- `node tests/demo.cjs`가 표시한 주소에서 문서 모드, ActiveX와 팝업을 확인할 수 있습니다. 테스트는 장비나 로그인 정보를 사용하지 않습니다.
- `Integration.ps1`은 현재 사용자의 Windows 등록을 임시로 변경한 뒤 제거합니다. 설치 이력이 없는 시험 계정에서 실행하세요.
- 배포 준비 순서는 [제출 체크리스트](docs/store/submission-checklist.ko.md)를 참고하세요.
