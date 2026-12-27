# Review and test instructions

For Chrome Web Store reviewers and release testers of extension 1.4.0 and Windows app 1.4.0.

## Text for reviewers

```text
Use CompatTab extension 1.4.0 in Chrome with the free Windows app 1.4.0. No account, payment, Java or special hardware is needed for this test.
Windows apps 1.2.0, 1.2.1 and 1.3.0 remain compatible. "Return to tab" requires version 1.3.0 or later of both components.

Windows installer
https://github.com/godxxy1229/CompatTab/releases/download/v1.4.0/CompatTab-Setup.exe

Installer SHA-256
929c71cb7519ad3ccebf93073b216e8b2cf5b50b4362ce087a6da622c853fe1b

Local test page
Extract https://github.com/godxxy1229/CompatTab/archive/refs/tags/v1.4.0.zip
In the extracted project folder, run node tests/demo.cjs with Node.js 20 or later. The page runs only on this PC. Skip "External link".

1. With the submitted extension installed, open the printed address in Chrome and click CompatTab. The connection check sends no site address to the app.
2. If prompted, click "Download Windows installer". Run it only if the SHA-256 matches and the digital signature is valid. Select "Install" and return to the CompatTab tab. Click "Check connection" if needed.
3. Check the requested site and click "Open with CompatTab". Compare the toolbar's IE mode with the page. Try "Test MSXML 6.0". If blocked, leave security settings unchanged.
4. Click the site in the toolbar. Check "Current site" and "Mode in use". Choose "Enter an address in a new tab". The address field should be blank. Close that new tab.
5. Choose "Separate window". In the viewer, type sample in "Test text (local only)". In the original CompatTab tab, click "Return to tab". The field should still contain sample.
6. Click "End session" and press Esc. The text should remain. Click "End session" again and confirm in the panel to close the viewer. Press Ctrl+C in the terminal to stop the server.
```

### Short version

For a dashboard field that cannot hold the full text. It stays under 500 characters.

```text
Windows only. No account needed. Open the local test page in Chrome, click CompatTab, verify and install the app if prompted, then click "Open with CompatTab". With both components at 1.4.0, choose "Separate window", type sample in "Test text (local only)" and click "Return to tab" in the CompatTab tab. The text should remain. For the test page, steps and installer hash, see https://github.com/godxxy1229/CompatTab/blob/v1.4.0/docs/store/review-instructions.md
```

## Source builds and offline preview

The steps above use the store package and the Windows viewer. The [unpacked source extension and preview ZIP](../../BUILD.md#test-the-source-extension) omit the installer link. With the app installed, use `node tests/demo.cjs` to test the same local page in the real viewer.

The separate [offline demo](../../BUILD.md#offline-demo) (`CompatTab-Preview.html`) simulates setup, site visits, copying and window changes. It cannot verify ActiveX or a real return to the tab.

## Release tests

Use a clean Windows test account, a temporary Chrome profile and local test pages you control. Simulate other addresses and failures. Record results separately with the Windows, Chrome, extension and app versions. Omit addresses and personal data.

| Area | Steps | Expected result |
| --- | --- | --- |
| First installation | Click the extension without the app, install it and return to the tab | The connection is checked again and the requested address is still available. The site opens after one click on **Open with CompatTab**. |
| Saved confirmation | Run the [simulated checks](#simulated-extension-checks) with empty extension storage | Only a successful send of `open` to the selected app saves `confirmed.v1` with the value `1`. |
| Address privacy | Run the connection check with the app missing, too old or blocked | No site address reaches the Windows app and no request goes to the target site. |
| Private IPv4 | Simulate toolbar clicks on a private IPv4 address before and after the first confirmation | The first use needs one click on **Open with CompatTab**. Later uses open directly. |
| Other addresses | Test a domain, public IP address, localhost and IPv6 | The address is shown and needs confirmation every time. |
| Rejected addresses | Use fixtures for `file:`, `chrome:` and URLs with embedded credentials | The address is not opened. |
| IE and ActiveX | Open the test page with the IE11 option on and off | The document mode and ActiveX result are recorded separately. A policy block is recorded as a failure to run. |
| Document modes | Choose **IE 8** and confirm **Reopen in IE 8**. Visit **Second page**, then use **Back** and **Forward**. | The original page reopens in the selected mode. The second page requests IE 11. **Site details** distinguishes the selected mode from the mode in use. |
| Tabs and windows | Switch tabs, resize, minimize, change zoom, detach and close | The attached viewer hides with its tab. Closing the tab ends the session even in a separate window. |
| Return to tab | Repeat step 5 above with both components at 1.4.0. Detach again and move the CompatTab tab to another Chrome window. | Returning preserves the document and input. After the move, **Show window** remains available and **Return to tab** stays hidden for this session. |
| Full screen | Enter with the toolbar button and F11, in the tab and in a separate window. Let the exit button hide, then move the mouse to the top center. Leave with the exit button, F11 and Esc. | The viewer fills its current monitor. The exit button appears at the top center for 2 seconds, hides and returns when the mouse moves there. F11 and Esc work in the viewer while it is hidden. The previous size and position return. |
| HTTP to HTTPS | Move from port 80 to port 443 on the same host | Navigation continues without a question. The toolbar shows the HTTPS site. |
| HTTP only | Open the local demo | It opens over HTTP. CompatTab does not switch it to HTTPS. |
| HTTPS to HTTP | Follow a link from an HTTPS page to an HTTP page. Start on an HTTP page, approve an HTTPS site and try to return. | Navigation stops in both cases. The HTTP page opens again in a new session. |
| Other ports | Move from HTTP to HTTPS on the same host when either side uses a non-default port | The app asks before continuing. |
| Another HTTPS site | Use a controlled local destination. Choose **Cancel**, then retry and select **Allow this site** after one second. | Declining keeps the current page. Approval covers only that protocol, host and port, and ends with the viewer. |
| Another HTTP site | Follow a link to a different HTTP site | Navigation stops without offering approval. |
| Server redirects | Redirect on the server to a site that has not been approved | No question appears. The page is hidden and the status says the destination is not confirmed. Record whether that server received the request. |
| Pop-ups | Test the default state, a same-site pop-up, another HTTPS site, a later move inside the pop-up and a fifth pop-up | Pop-ups start blocked. Another site needs approval even when pop-ups are allowed. No more than four open. The permission resets in a new session. |
| Frames | Load a page with a frame from another site | The app does not offer approval for the frame. Record which parts of the page work. |
| Warnings and prompts | Test an invalid certificate and a server sign-in prompt | CompatTab does not bypass or answer them. Record the result. |
| Site shown | Inspect messages from the app after a move to a URL with a path, query and fragment, and after a pop-up opens | The extension receives only the scheme, host and port of the main page. |
| Previous release | Pair 1.4.0 with 1.3.0 in both directions using protocol 1 | Pages open and **Return to tab** keeps the existing session. |
| Empty tab | Leave the blank address form in the background for at least 30 seconds and return to it | The unused native connection is released and checked again on return. An active session, a requested site, a typed address or an explicit IE mode keeps the connection. |
| Mixed versions | Pair 1.4.0 with 1.2.0 and 1.2.1 in both directions using protocol 1 | Pages open without an update prompt. IE modes and **Show window** remain available. **Return to tab** is absent. |
| Older versions | Pair 1.4.0 with 1.1.5 and 1.1.4 in both directions | With 1.1.5, site approval and the full screen button in the tab work. With 1.1.4, that button is hidden, and navigation and pop-ups stay on the original protocol, host and port. |
| Required update | Use an app below the minimum version, 1.1.0 | Installed and required versions are shown. No address is sent. |
| Connection failures | Test a missing registration, Chrome policy block and an app that does not respond | Each state offers suitable recovery steps. |
| Slow response | Simulate delayed tab details, an app that stalls during startup and a delayed return to the original tab | A failed tab check allows retry. A stalled viewer offers recovery without resending the URL. A late return is distinguished from a failed return. |
| Long address | Paste an address over 4,096 characters or one that exceeds the limit after encoding | The viewer does not open a shortened address. |
| Existing Local IE | Simulate installation and removal beside a Local IE test fixture | The other app's files and settings stay intact. |
| Installation failure | Run setup while a viewer is open and simulate a failed file change | Open work is not closed by force. Previous files and registration are restored. |
| Removal | Remove the app from Windows Settings and the extension from Chrome. Repeat with the installer. | Only items created by CompatTab are removed. The saved confirmation is deleted with the extension. |
| Languages | Repeat installation, site approval, errors, updates and removal in ko, en, ja, zh_CN and zh_TW | Text is complete, readable and not cut off. An unsupported language falls back to English. |

Fix and test again before release if a core function fails, an address is exposed, another app's registration is damaged or a signature does not match.

### Simulated extension checks

Use synthetic addresses and mock app messages. Stub `navigator.clipboard.writeText` to avoid system clipboard history or sync.

- **First confirmation.** Start with empty extension storage. Select a non-default IE mode such as **IE 8** before clicking **Open with CompatTab**. Pause the selected app's `hello` reply. **Default mode** skips this check and sends `open` immediately. Try **Cancel**, a failed check and a failed send separately. None should create a record. After the extension successfully sends `open` to the selected app, expect only `confirmed.v1` set to `1`, even before the page loads.
- **Copy site address.** Open **Site details** before the app reports a valid current origin. Copy should be unavailable. Have the app report a different origin for the main page, including a non-default port. Only clicking **Copy site address** should write that scheme, host and port. Check that the write excludes credentials, paths, queries, fragments and pop-up addresses. Expect no clipboard reads or clipboard permissions.
- **Blank tab.** Stub `chrome.tabs.create` and choose **Enter an address in a new tab**. Expect only the extension's `viewer.html` URL without a query or fragment. Load that URL in the test fixture and verify the address field is empty and no `open` is sent. Check that copying and opening a blank tab make no website requests and add no extension storage entries.
- **Connection status.** Report the starting origin along with a timeout before the first completed page. It must still be labelled as requested. Select the timeout notice to see the next step. A blocked pop-up, an unavailable pop-up feature and a failure after pop-ups have been allowed should each have different guidance.
- **Keep working.** Start a session, then select **End session**. Press Esc. The same document and pop-up preference should remain in place. Select **End session** again and confirm to return to a blank start screen. Closing the tab itself still closes the viewer.
