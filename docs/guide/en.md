# CompatTab user guide

[한국어](ko.md) · **English** · [日本語](ja.md) · [简体中文](zh_CN.md) · [繁體中文](zh_TW.md)

> **Extension and Windows app 1.2.1** · The Windows app needs no update if you already have version 1.2.0.

CompatTab opens websites that need the Internet Explorer engine or ActiveX in a Windows viewer placed over a Chrome tab. It’s free and requires no account.

## Before you start

- A Windows PC with the built-in Internet Explorer components and .NET Framework 4.8 or later
- Chrome 116 or later
- The free CompatTab Windows app, installed separately
- Any **32-bit ActiveX control** the website needs, obtained from the organization that runs the site

## Install

1. [Add CompatTab from the Chrome Web Store](https://chromewebstore.google.com/detail/bhekndcladimmpioiinnpjlcofeoeiio?hl=en).
2. Open the website you need and click the CompatTab button. Your original tab stays open.
3. CompatTab checks for its Windows app. No website address is sent during this check. If prompted, click **Download Windows installer** to save the [signed installer](https://github.com/godxxy1229/CompatTab/releases/download/v1.2.1/CompatTab-Setup.exe) as `CompatTab-Setup.exe`.
4. Right-click the file and open **Properties > Digital Signatures**. Select the signature and click **Details**. Run the file only if Windows says "This digital signature is OK."
5. Run the downloaded file and click **Install** once. Setup closes automatically on success if there are no notices.
6. Return to the CompatTab tab. It checks the connection again automatically. If the screen does not change, click **Check connection**.
7. Check the requested site and the note about how its address is used, then click **Open with CompatTab**.

Under **Options**, you can view the install location or change the IE11 setting. **Use IE11 by default (recommended)** is preselected for new installs. Setup preserves existing preferences.

To confirm that you have the official file, run `Get-FileHash .\CompatTab-Setup.exe` in PowerShell from the download folder. The result should match the value in `SHA256SUMS.txt` for the same version on the [release page](https://github.com/godxxy1229/CompatTab/releases).

The app is installed for your Windows account only, in `%LOCALAPPDATA%\Programs\CompatTab`. Windows may show a warning for a newly released file even when its signature is valid.

## Open a website

No site registration is needed. Some addresses require confirmation each time you open them.

| Address | What happens when you click CompatTab |
| --- | --- |
| Domain name, public IP address, localhost, IPv6 | Check the address and click **Open with CompatTab** each time. |
| Private IPv4 address (10.x.x.x, 172.16–31.x.x, 192.168.x.x) | After the first confirmation, click the extension button to open directly. |
| Chrome page or new tab | Lets you type an HTTP or HTTPS address |

If you type an address without a protocol, CompatTab uses HTTP. Type `https://` for HTTPS sites.

Chrome cookies, passwords, form entries and POST requests are not transferred. Sign in again inside the viewer when the site asks.

## Use the viewer

- **Default mode** uses the setup preference. Choose IE7 through IE11 before opening or in the tab toolbar. In the standalone app, use the menu beside the address field. Sites can override your choice. The status shows the active mode.
- Switching starts a fresh session at the original address. Save your work first. Form entries and pop-up permissions do not carry over.
- The viewer checks the plug-in only when it detects Java applet markup. For a Java notice, ask the site provider about its signed applet and the 32-bit Java 8 browser plug-in. Keep security settings unchanged. Java is not bundled.
- **Back** and **Forward** move through pages. **Reopen the original address** returns to the page you started with.
- The toolbar shows the protocol, host and port of the main page and the detected IE document mode.
- **Pop-ups blocked** is the default. Click it to change to **Pop-ups allowed**, then repeat the action on the page. Up to four pop-ups can be open. The permission ends with the session.
- **Full screen** fills the screen with the viewer, from the tab or a separate window. Click the toolbar button, or click inside the page and press **F11**.
- To leave full screen, press **Esc** or **F11**, or click **Exit full screen (Esc)** at the top center. The button hides after 2 seconds. Move the pointer to the center of the screen's top edge to show it again. It stays visible while the pointer is over it.
- Some website controls have their own full screen, which may behave differently. Use the viewer's full screen button where you can.
- **Separate window** moves the viewer out of the tab. The two remain connected.
- **End session** closes the viewer. Closing the CompatTab tab does the same, so save your work first.

## Moving between sites

| Where a page leads | What happens |
| --- | --- |
| Same host, from HTTP on port 80 to HTTPS on port 443 | Continues without asking. |
| A site that uses only HTTP | Opens as usual. CompatTab does not force HTTPS. |
| Another HTTPS site, including another port on the same host, through a link or script | The Windows app shows the site and asks. Click **Allow this site** only if you recognize and trust it. |
| A server redirect to a site you have not approved | Stops and hides the page without asking. That server may already have received the request. |
| Another HTTP site, or from HTTPS back to HTTP | Stops. **Reopen the original address** cannot return to HTTP either. To go back to an HTTP start page, end the session and open it again. |

- An approval covers only the protocol, host and port shown, in the current viewer. A new viewer asks again.
- A pop-up from another HTTPS site needs both **Pop-ups allowed** and site approval. Moving to a new site inside a pop-up may ask again.
- CompatTab does not bypass certificate or security warnings. Frames from another site are blocked, even if you approved that site. Sign-in through other domains or authentication services and server sign-in prompts may not work.
- If **Stopped, destination not confirmed** or **Stopped, navigation not supported** appears, try opening the final address directly. Some sites cannot be used this way.

## Update

Chrome automatically updates the extension installed from the store.

When a newer Windows app is required, CompatTab shows the installed and required versions and does not send the website address. To update, save your work, close all CompatTab tabs and windows, then download and run the new `CompatTab-Setup.exe`. The version comparison takes place on your PC, using the minimum version included in the extension.

## Troubleshooting

| Problem | What to try |
| --- | --- |
| The Windows app is not found | Install it under the same Windows account that runs Chrome, return to the tab and click **Check connection**. |
| Access was denied | On a work PC, ask your administrator whether Chrome policy allows the CompatTab extension and the native messaging host `org.compattab.viewer`. Reinstalling may not help. |
| The Windows app does not respond | Close other CompatTab tabs and windows and click **Try again**. Restart Chrome if that fails. Reinstall if the problem remains. |
| **Incompatible connection** appears | Check that the extension and Windows app are compatible. |
| Setup reports that files are in use | Save your work, close all CompatTab tabs and windows, then run setup again. |
| The viewer is hidden or out of place | Enlarge the Chrome window, close side and bottom panels, or use **Separate window**. |
| ActiveX does not run | Install the site's official 32-bit control and check your organization's Windows policy. Controls available only in 64-bit form are not supported. Keep your Windows security settings unchanged. |
| Navigation stops during sign-in | Try opening the final HTTPS address directly. Sign-in across several sites may still not work. See [Moving between sites](#moving-between-sites). |
| A pop-up does not open | Change to **Pop-ups allowed** and try again. If four pop-ups are open, close one first. Pop-ups from another HTTPS site also require your approval for that site. |
| An old page looks broken in IE11 mode | Choose the mode recommended by the site. |

## Limits and safety

- CompatTab uses the 32-bit Windows WebBrowser component. Results can differ from IE mode in Edge.
- Chrome's find, print, capture and other extensions may not work inside the viewer.
- Navigation limits and site approval do not isolate network traffic. Page resources, redirects and ActiveX controls can contact other servers.
- IE and ActiveX are old technologies. Open only sites you trust and need.

## Uninstall

1. Save your work and close all CompatTab tabs and windows.
2. Open Windows **Settings > Apps**, find **CompatTab** and uninstall it. You can also run `CompatTab-Setup.exe` and choose to remove the app.
3. Remove CompatTab at `chrome://extensions`. This also deletes the saved first confirmation.

ActiveX controls, website data stored by Windows and any earlier Local IE installation are separate and stay in place.

See the [privacy notice](../../PRIVACY.md#english) for details about addresses and local data.
