# CompatTab user guide

[한국어](ko.md) · **English** · [日本語](ja.md) · [简体中文](zh_CN.md) · [繁體中文](zh_TW.md)

> **Extension 1.4.0 · Windows app 1.4.0**
>
> Windows app versions 1.2.0, 1.2.1 and 1.3.0 still work. **Return to tab** requires both the extension and the Windows app to be version 1.3.0 or later.

CompatTab opens websites that need the Internet Explorer engine or ActiveX in a Windows viewer placed over a Chrome tab. It’s free and requires no account.

## Before you start

- A Windows PC with the built-in Internet Explorer components and .NET Framework 4.8 or later
- Chrome 116 or later
- The free CompatTab Windows app, installed separately
- Any **32-bit ActiveX control** the website needs, obtained from the organization that runs the site

## Install

1. [Add CompatTab from the Chrome Web Store](https://chromewebstore.google.com/detail/bhekndcladimmpioiinnpjlcofeoeiio?hl=en).
2. Open the website you need and click the CompatTab button. Your original tab stays open.
3. CompatTab checks for its Windows app without sending the website address. If prompted, click **Download Windows installer** to save [CompatTab-Setup.exe](https://github.com/godxxy1229/CompatTab/releases/download/v1.4.0/CompatTab-Setup.exe).
4. Right-click the file and open **Properties > Digital Signatures**. Select the signature and click **Details**. Run the file only if Windows says "This digital signature is OK."
5. Run the file and click **Install** once. If the window stays open after installation, read any notices and click **Close**.
6. Return to the CompatTab tab. It checks the connection again automatically. If the screen does not change, click **Check connection**.
7. Check **Requested site** and read how the address is used. Click **Open with CompatTab** only if you trust the site.

Under **Options**, you can view the install location or change the IE11 setting. **Use IE11 by default (recommended)** is preselected for new installs. Setup preserves existing preferences.

For an additional check, run `Get-FileHash .\CompatTab-Setup.exe` in PowerShell from the download folder. Compare the result with the installer entry in `SHA256SUMS.txt` on the [1.4.0 release page](https://github.com/godxxy1229/CompatTab/releases/tag/v1.4.0).

The app is installed for your Windows account only, in `%LOCALAPPDATA%\Programs\CompatTab`. Windows may show a warning for a newly released file even when its signature is valid.

## Open a website

No site registration is needed. To change the address on the confirmation screen, click **Enter a different address**.

| Address | What happens when you click CompatTab |
| --- | --- |
| Domain name, public IP address, localhost, IPv6 | Check the address and click **Open with CompatTab** each time. |
| Private IPv4 address | Opens directly after your first confirmation. |
| Chrome page or new tab | Enter an HTTP or HTTPS address. |

If CompatTab can’t get the address, enter it or try again from the original tab. Include `https://` for HTTPS sites. If you omit the protocol, check the HTTP site shown above the field.

When you open a site, the Windows app receives the full address. The extension records your first confirmation only after it successfully sends the request. This record contains no address.

Chrome cookies, passwords, form entries and POST requests are not transferred. Sign in again inside the viewer when the site asks.

## Use the viewer

- **Default mode** uses your setup preference. Choose IE7 through IE11 under **IE mode** before opening a site or in the tab toolbar. In the standalone app, use **Compatibility mode**.
- Save your work, choose a mode, then check the version on the button (for example, **Reopen in IE 8**). Reopening starts a new session at the original address. Form entries and pop-up permissions are lost.
- The viewer checks the plug-in only when it detects Java applet markup. For a Java notice, ask the site provider about its signed applet and the 32-bit Java 8 browser plug-in. Keep security settings unchanged. Java is not bundled.
- **Back** and **Forward** move through pages. **Reopen the original address** returns to the page you started with.

### Site details

Click the site address in the tab toolbar to compare **Selected mode** with **Mode in use** when available. A site can override your choice. Press **Esc** to close the panel.

- **Copy site address** appears only when **Current site** is shown (Windows app 1.1.5 or later). It copies just the protocol, host and any displayed port. Sign-in details, the page path and anything after `?` or `#` are excluded. If prompted, press **Ctrl+C** to copy the selected address.
- **Enter an address in a new tab** opens a blank address field in another CompatTab tab. Your current session stays open.

### Pop-ups and full screen

- **Pop-ups blocked** is the default. Click it to change to **Pop-ups allowed**, then repeat the action on the page. Up to four pop-ups can be open. The permission ends with the session.
- Click a pop-up alert, a blocked navigation notice or **Response delayed** for help. After a pop-up is blocked, click **Allow pop-ups** only if you trust the site.
- Click **Full screen** in the tab or **Full screen (F11)** in a separate window. You can also click inside the page and press **F11**.
- To leave full screen, press **Esc** or **F11**, or click **Exit full screen (Esc)** at the top center. The button hides after 2 seconds. Move the pointer to the center of the screen's top edge to show it again. It stays visible while the pointer is over it.
- Some website controls have their own full screen, which may behave differently. Use the viewer's full screen button where you can.

### Separate window and session controls

- Click **Separate window** and leave the CompatTab tab open. To bring the viewer back without losing your session or form entries, click **Return to tab** in that same CompatTab tab.
- Moving the CompatTab tab to another Chrome window hides **Return to tab** for the rest of the session. **Show window** still brings the viewer to the front.
- Save your work before closing. Click **End session** in the tab, then confirm in the panel to close the viewer and its pop-ups. Click **Keep viewing** or press **Esc** to cancel. Closing the CompatTab tab or viewer window directly ends the session without this prompt.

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
- If navigation stops and you know the final HTTPS address, choose **Enter an address in a new tab**. Only enter a trusted address. You may need to sign in again.

## Update

Chrome automatically updates the extension installed from the store. Version 1.4.0 needs no additional Chrome permissions.

The extension checks the Windows app version on your PC. If the app is too old, CompatTab shows the installed and required versions without sending the website address.

To update the Windows app, save your work and close all CompatTab tabs and windows. Download and verify `CompatTab-Setup.exe` as described in [Install](#install), then run it and click **Update**.

## Troubleshooting

| Problem | What to try |
| --- | --- |
| The Windows app is not found | Install it under the same Windows account that runs Chrome, return to the tab and click **Check connection**. |
| Access was denied | On a work PC, ask your administrator whether Chrome policy allows the CompatTab extension and the native messaging host `org.compattab.viewer`. Reinstalling may not help. |
| The Windows app does not respond | Close other CompatTab tabs and windows and click **Try again**. Restart Chrome if that fails. Reinstall if the problem remains. |
| **Incompatible connection** appears | Check that the extension and Windows app are compatible. |
| Setup reports that files are in use | Save your work, close all CompatTab tabs and windows, then run setup again. |
| The viewer is hidden or out of place | Enlarge the Chrome window, close side and bottom panels, or use **Separate window**. |
| **Return to tab** fails | The separate window stays open. Close any site confirmation dialog, exit full screen in the viewer, enlarge the Chrome window and try again. |
| ActiveX does not run | Install the site's official 32-bit control and check your organization's Windows policy. Controls available only in 64-bit form are not supported. Keep your Windows security settings unchanged. |
| Navigation stops during sign-in | Try opening the final HTTPS address directly. Sign-in across several sites may still not work. See [Moving between sites](#moving-between-sites). |
| A pop-up does not open | Change to **Pop-ups allowed** and try again. If four pop-ups are open, close one first. If you see **Pop-ups unavailable**, contact your administrator. |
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

## Offline demo and source builds

Open `CompatTab-Preview.html` from the separate preview package to try a sample page offline. The demo doesn’t visit sites, download files, install the app or change the clipboard.

**For developers only** — If you load the source `extension` folder or the unpacked preview extension in Chrome, the **Download Windows installer** button is hidden. Opening real sites still requires the Windows app. See [Local build](../../BUILD.md#local-build).
