# Review and test instructions

For Chrome Web Store reviewers and release testers of extension 1.2.1 and Windows app 1.2.1.

## Text for reviewers

```text
CompatTab 1.2.1 requires a Windows PC and its free companion app. No account, payment or special hardware is needed.

Installer (digitally signed, with a timestamp)
https://github.com/godxxy1229/CompatTab/releases/download/v1.2.1/CompatTab-Setup.exe

Installer SHA-256
a8913b568be1a989c8b207593dfde5a194a7a06305627d3d44e44e9b3b4f3f8f

Test page
Extract https://github.com/godxxy1229/CompatTab/archive/refs/tags/v1.2.1.zip and run node tests/demo.cjs in the extracted folder with Node.js 20 or newer. The page is available only on this PC. Press Ctrl+C to stop it.

1. Install the extension and open the address shown by the script in Chrome.
2. Click the CompatTab toolbar button. A new tab checks for the Windows app and shows the setup screen. No URL has been sent to the Windows app.
3. Run the signed CompatTab-Setup.exe and select Install once. It installs for the current Windows user and closes automatically on a clean installation. An existing 1.2.0 Windows app can stay installed.
4. Return to the CompatTab tab. It checks the connection again automatically. If needed, click "Check connection".
5. Check the requested site and click "Open with CompatTab". The page opens and the toolbar shows the current site and IE document mode. Click "Test MSXML 6.0" to see the result of the 32-bit ActiveX check. A Windows policy may block it.
6. Click "Second page", then use Back and Forward.
7. Switch to another Chrome tab and return. The viewer hides and appears with its tab.
8. Click the "Full screen" toolbar button. The viewer fills the screen. "Exit full screen (Esc)" appears at the top center for 2 seconds, then hides. Move the mouse to the top center to bring it back and click it to return. Then click inside the page, press F11 to enter again and Esc or F11 to leave.
9. Click "Open a pop-up". Pop-ups are blocked by default. Change "Pop-ups blocked" to "Pop-ups allowed" and click the link again. The pop-up opens. Up to four can be open at once. Close the pop-up before the next step.
10. Click "External link". The Windows app shows the destination site and asks whether to continue. Choose "Cancel" and the test page stays open. Click the link again and choose "Allow this site", which becomes available after one second. The external HTTPS site opens and the toolbar shows its protocol, host and port. This step needs version 1.1.5 or later of both the extension and the Windows app.
11. CompatTab does not return from HTTPS to HTTP. To use the test page again, click "End session", return to the original tab and open the page with CompatTab again. The earlier approval has ended.
12. Choose IE 8 in the toolbar, confirm reopening and check that the test page shows IE 8. Return to Default.
13. Click "Separate window", then close the CompatTab tab. The viewer closes too.
```

### Short version

For a dashboard field that cannot hold the full text. It stays under 500 characters.

```text
Windows only. No account or Java installation needed. Click CompatTab on a website, install the signed companion app from the setup screen, return to the tab and click "Open with CompatTab". Choose IE 8 in the toolbar and confirm to reopen the original address. Pop-ups require approval. Full steps, installer hash and a local test page are at https://github.com/godxxy1229/CompatTab/blob/v1.2.1/docs/store/review-instructions.md
```

## Release tests

Use a clean Windows test account, a temporary Chrome profile and test pages you control, without real addresses or accounts. The table lists expected behavior. Record the results separately with the Windows, Chrome, extension and app versions.

| Area | Steps | Expected result |
| --- | --- | --- |
| First installation | Click the extension without the app, install it and return to the tab | The connection is checked again and the requested address is still available. The site opens after one click on **Open with CompatTab**. |
| Saved confirmation | Inspect the extension's localStorage before and after the first **Open with CompatTab** click | It is empty before the click. Afterwards it contains only `confirmed.v1` with the value `1`. |
| Address privacy | Run the connection check with the app missing, too old or blocked | No site address reaches the Windows app and no request goes to the target site. |
| Private IPv4 | Click the extension on a private IPv4 test server before and after the first confirmation | The first use needs one click on **Open with CompatTab**. Later uses open directly. |
| Other addresses | Test a domain, public IP address, localhost and IPv6 | The address is shown and needs confirmation every time. |
| Rejected addresses | Test `file:`, `chrome:` and a URL containing a username and password | The address is not opened. |
| IE and ActiveX | Open the test page with the IE11 option on and off | The document mode and ActiveX result are recorded separately. A policy block is recorded as a failure to run. |
| Tabs and windows | Switch tabs, resize, minimize, change zoom, detach and close | The viewer stays with its tab and never covers another tab. Closing the tab ends the session. |
| Full screen | Enter with the toolbar button and F11, in the tab and in a separate window. Let the exit button hide, then move the mouse to the top center. Leave with the exit button, F11 and Esc. | The viewer fills its current monitor. The exit button appears at the top center for 2 seconds, hides and returns when the mouse moves there. F11 and Esc work in the viewer while it is hidden. The previous size and position return. |
| HTTP to HTTPS | Move from port 80 to port 443 on the same host | Navigation continues without a question. The toolbar shows the HTTPS site. |
| HTTP only | Open a device or intranet page that never uses HTTPS | It opens over HTTP. CompatTab does not switch it to HTTPS. |
| HTTPS to HTTP | Follow a link from an HTTPS page to an HTTP page. Start on an HTTP page, approve an HTTPS site and try to return. | Navigation stops in both cases. The HTTP page opens again in a new session. |
| Other ports | Move from HTTP to HTTPS on the same host when either side uses a non-default port | The app asks before continuing. |
| Another HTTPS site | Decline once, then approve | Declining keeps the current page. Approval covers only that protocol, host and port, and ends with the viewer. |
| Another HTTP site | Follow a link to a different HTTP site | Navigation stops without offering approval. |
| Server redirects | Redirect on the server to a site that has not been approved | No question appears. The page is hidden and the status says the destination is not confirmed. Record whether that server received the request. |
| Pop-ups | Test the default state, a same-site pop-up, another HTTPS site, a later move inside the pop-up and a fifth pop-up | Pop-ups start blocked. Another site needs approval even when pop-ups are allowed. No more than four open. The permission resets in a new session. |
| Frames | Load a page with a frame from another site | The app does not offer approval for the frame. Record which parts of the page work. |
| Warnings and prompts | Test an invalid certificate and a server sign-in prompt | CompatTab does not bypass or answer them. Record the result. |
| Site shown | Inspect messages from the app after a move to a URL with a path and query, and after a pop-up opens | The extension receives only the scheme, host and port of the main page. |
| Mixed versions | Pair a 1.2.1 part with 1.2.0, then with 1.1.5, then with 1.1.4, in both directions | Pages open without an update message. With 1.2.0 all document modes remain available. With 1.1.5, site approval and the full screen button in the tab work. With 1.1.4, that button is hidden, and navigation and pop-ups stay on the original protocol, host and port. |
| Required update | Use an app below the minimum version, 1.1.0 | Installed and required versions are shown. No address is sent. |
| Connection failures | Test a missing registration, Chrome policy block and an app that does not respond | Each state offers suitable recovery steps. |
| Existing Local IE | Install CompatTab beside Local IE, then remove each one separately | The remaining product and its settings still work. |
| Installation failure | Run setup while a viewer is open and simulate a failed file change | Open work is not closed by force. Previous files and registration are restored. |
| Removal | Remove the app from Windows Settings and the extension from Chrome. Repeat with the installer. | Only items created by CompatTab are removed. The saved confirmation is deleted with the extension. |
| Languages | Repeat installation, site approval, errors, updates and removal in ko, en, ja, zh_CN and zh_TW | Text is complete, readable and not cut off. An unsupported language falls back to English. |

Fix and test again before release if a core function fails, an address is exposed, another app's registration is damaged or a signature does not match.
