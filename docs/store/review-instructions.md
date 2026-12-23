# Review and test instructions

Draft for Chrome Web Store reviewers and release testers. It covers extension 1.1.4 and Windows app 1.1.4. The Windows installer and source archive are on GitHub. Use the local demo below until a public demonstration site is available.

## Text for reviewers

```text
CompatTab requires a Windows PC and its free companion app. No account, payment or special hardware is needed.

Installer: https://github.com/godxxy1229/CompatTab/releases/download/v1.1.4/CompatTab-Setup.exe
Signature: valid Authenticode signature with a timestamp
SHA-256: 1ad331f0b32c5c47a4e191ccd58d7db65cb058ba45b870cea5cec7407024f438
Test page: extract the source archive from https://github.com/godxxy1229/CompatTab/archive/refs/heads/main.zip and run node tests/demo.cjs with Node.js 20 or newer. Open the local address shown by the script. It listens only on this PC. Stop with Ctrl+C.

1. Install the extension and open the test page in Chrome.
2. Click the CompatTab toolbar button. A new tab checks for the Windows app and shows the setup screen. No URL has been sent to the Windows app.
3. Download CompatTab-Setup.exe and run it. It installs for the current Windows user.
4. Return to the CompatTab tab. It checks the connection again automatically. If needed, click "Check connection".
5. The tab shows the requested site and explains that the full address goes to the Windows app. Click "Open with CompatTab". This is the only agreement step. The extension saves confirmed.v1 = 1 in its localStorage, with no site information. The page opens, the toolbar shows the IE document mode, and click Test MSXML 6.0 to see the result of the 32-bit ActiveX check.
6. Follow a link on the test page, then use Back and Forward.
7. Switch to another Chrome tab and return. The viewer hides and appears with its tab.
8. Click the pop-up test. It is blocked. Change "Pop-ups blocked" to "Pop-ups allowed" and repeat it. The same-origin pop-up opens.
9. Click the external link on the test page. Navigation to another origin is blocked.
10. Click "Separate window", then close the CompatTab tab. The viewer closes too.
```

## Test page

Run `node tests/demo.cjs` or host the two files in [docs/demo](../demo) on a dedicated static site. Share the public URL only after verification.

### Required features

- Public HTTPS hosting with no sign-in, tracking or personal data
- Two pages on the same origin for back and forward checks
- Visible text showing `document.documentMode`
- A check of a standard 32-bit ActiveX component included with Windows, with separate results for success and policy blocking
- One same-origin pop-up and one link to a different origin

## Release test matrix

Use a clean Windows test account, a temporary Chrome profile and test pages without real addresses or accounts. Record the Windows, Chrome, extension and app versions with each result.

| Area | Steps | Expected result |
| --- | --- | --- |
| First installation | Click the extension without the app, install it and return to the tab | The download screen asks for no agreement. The connection is checked again and the requested address is still available. The site opens after one click on **Open with CompatTab**. Developer mode is not needed. |
| Saved confirmation | Inspect the extension's localStorage before and after the first **Open with CompatTab** click | It is empty before the click. Afterwards it contains only `confirmed.v1` with the value `1` and no site information. |
| Address privacy | Run the connection check with the app missing, too old or blocked | No site address reaches the Windows app and no request goes to the target site. |
| Private IPv4 | Click the extension on a test server at a private IPv4 address before and after the first confirmation | The first use needs one click on **Open with CompatTab**. Later uses open directly. |
| Other addresses | Test a domain, public IP address, localhost and IPv6 | The address is shown and needs confirmation every time. |
| Rejected addresses | Test `file:`, `chrome:` and a URL containing a username and password | The address is not opened. |
| IE and ActiveX | Open the test page with the IE11 option on and off | The document mode and ActiveX result are recorded separately. A policy block is recorded as a failure to run. |
| Tabs and windows | Switch tabs, resize, minimize, change zoom, detach and close | The viewer stays with its tab and never covers another tab. Closing the tab ends the session. |
| Pop-ups | Test blocked, allowed, a fifth pop-up and another origin | Up to four same-origin pop-ups open after permission is given. Permission resets in a new session. |
| Compatible older app | Use an older app that meets the minimum version | The site opens without an update message. |
| Required update | Use an app below the minimum version | Installed and required versions are shown. No address is sent. |
| Connection failures | Test a missing registration, Chrome policy block and an app that does not respond | Each state offers suitable recovery steps. |
| Existing Local IE | Install CompatTab beside Local IE, then remove each one separately | The remaining product and its settings still work. |
| Installation failure | Run setup while a viewer is open and simulate a failed file change | Open work is not closed by force. Previous files and registration are restored. |
| Removal | Remove the app from Windows Settings and the extension from Chrome. Repeat with the installer. | Only items created by CompatTab are removed. The saved confirmation is deleted with the extension. |
| Languages | Repeat installation, errors, updates and removal in ko, en, ja, zh_CN and zh_TW | Text is complete, readable and not cut off. An unsupported language falls back to English. |

Any failed core function, exposed address, damaged registration for another app or signature mismatch must be fixed and tested again before release.
