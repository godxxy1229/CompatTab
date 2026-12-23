# CompatTab user guide

[한국어](ko.md) · **English** · [日本語](ja.md) · [简体中文](zh_CN.md) · [繁體中文](zh_TW.md)

> **Windows 1.1.4 and extension 1.1.4.** The Chrome Web Store listing is pending. For now, load the extension folder from the [source archive](https://github.com/godxxy1229/CompatTab/archive/refs/heads/main.zip) in developer mode and use the [signed Windows installer](https://github.com/godxxy1229/CompatTab/releases/download/v1.1.4/CompatTab-Setup.exe). See [BUILD.md](../../BUILD.md) for details. The store instructions below apply after publication.

CompatTab opens websites that need the Internet Explorer engine or ActiveX in a Windows viewer placed over a Chrome tab. It is free, needs no account and is not affiliated with Microsoft or Google.

## Before you start

- A Windows PC with the built-in Internet Explorer components and .NET Framework 4.8 or later
- Chrome 116 or later
- The free CompatTab Windows app, installed separately
- Any **32-bit ActiveX control** the website needs, obtained from the organization that runs the site

## Install

1. Add **CompatTab** from the Chrome Web Store. Pin it from Chrome's Extensions menu if you want the button to stay visible.
2. Open the website you need and click the CompatTab button. Your original tab stays open.
3. CompatTab checks for its Windows app. No website address is sent during this check. When the setup screen appears, click **Download Windows installer** and save `CompatTab-Setup.exe`.
4. Right-click the file and open **Properties > Digital Signatures**. Select the signature and click **Details**. Run the file only if Windows says "This digital signature is OK."
5. Run the installer. Keep the IE11 option selected unless your site needs an older document mode.
6. Return to the CompatTab tab. It checks the connection again automatically. If the screen does not change, click **Check connection**.
7. Check the requested site and the note about how its address is used, then click **Open with CompatTab**.

To confirm that you have the official file, run `Get-FileHash .\CompatTab-Setup.exe` in PowerShell from the download folder. The result should match the value in `SHA256SUMS.txt` for the same version on the [release page](https://github.com/godxxy1229/CompatTab/releases).

The app is installed for your Windows account only, in `%LOCALAPPDATA%\Programs\CompatTab`. You can delete the downloaded installer afterwards. Windows may show a warning for a newly released file even when its signature is valid.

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

- **Back** and **Forward** move through pages. **Reopen the original address** returns to the page you started with.
- The toolbar shows the connected site and the detected IE document mode.
- **Pop-ups blocked** is the default. Click it to change to **Pop-ups allowed**, then repeat the action on the page. Up to four pop-ups from the same origin can be open. The permission ends with the session.
- **Separate window** moves the viewer out of the tab. The two remain connected.
- **End session** closes the viewer. Closing the CompatTab tab does the same, so save your work first.

## Update

Chrome updates the extension automatically. The Windows app keeps working for as long as it is compatible.

When a newer Windows app is required, CompatTab shows the installed and required versions and does not send the website address. Save your work, close all CompatTab tabs and windows, then download and run the new `CompatTab-Setup.exe`. The version comparison takes place on your PC, using the minimum version included in the extension.

## Troubleshooting

| Problem | What to try |
| --- | --- |
| The Windows app is not found | Install it under the same Windows account that runs Chrome, return to the tab and click **Check connection**. |
| Access was denied | On a work PC, ask your administrator whether Chrome policy allows the CompatTab extension and the native messaging host `org.compattab.viewer`. Reinstalling may not help. |
| The Windows app does not respond | Close other CompatTab tabs and windows and click **Try again**. Restart Chrome if that fails. Reinstall if the problem remains. |
| **Incompatible connection** appears | Check that the extension and the Windows app come from the same release. A preview app does not work with the store extension. |
| Setup reports that files are in use | Save your work, close all CompatTab tabs and windows, then run setup again. |
| The viewer is hidden or out of place | Enlarge the Chrome window, close side and bottom panels, or use **Separate window**. |
| ActiveX does not run | Install the site's official 32-bit control and check your organization's Windows policy. Controls available only in 64-bit form are not supported. Keep your Windows security settings unchanged. |
| Navigation stops during sign-in | The protocol, host and port must stay the same. If a site moves from HTTP to HTTPS, open its final HTTPS address directly. Sign-in across several domains is not supported. |
| A pop-up does not open | Change to **Pop-ups allowed** and try again. Pop-ups from another origin stay blocked. |
| An old page looks broken in IE11 mode | Close CompatTab, run setup again and clear the IE11 option. |

## Limits and safety

- CompatTab uses the 32-bit Windows WebBrowser component. Results can differ from IE mode in Microsoft Edge.
- Chrome's find, print, capture and other extensions may not work inside the viewer.
- Navigation limits do not isolate network traffic. Page resources, redirects and ActiveX controls can contact other servers.
- IE and ActiveX are old technologies. Open only sites you trust and need.

## Uninstall

1. Save your work and close all CompatTab tabs and windows.
2. Open Windows **Settings > Apps**, find **CompatTab** and uninstall it. You can also run `CompatTab-Setup.exe` and choose to remove the app.
3. Remove CompatTab at `chrome://extensions`. This also deletes the saved first confirmation.

ActiveX controls, website data stored by Windows and any earlier Local IE installation are separate and stay in place.

See the [privacy notice](../../PRIVACY.md#english) for details about addresses and local data.
