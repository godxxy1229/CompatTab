# Chrome Web Store privacy answers

These **Privacy practices** answers cover extension 1.4.0 and Windows app 1.4.0. Before certifying, compare them with the final build, the extension notice and [PRIVACY.md](../../PRIVACY.md), effective 2026-12-27 (KST).

## Single purpose

```text
CompatTab opens a user-selected HTTP or HTTPS page that requires the Internet Explorer engine or 32-bit ActiveX in a Windows viewer aligned with a Chrome tab, and controls that viewer from the tab. It requires the free CompatTab companion app for Windows.
```

## Permission justifications

Extension 1.4.0 requests the same two permissions as 1.2.0, 1.2.1 and 1.3.0. It requests no clipboard permissions. Navigation between sites takes place in the Windows viewer.

### activeTab

```text
When the user clicks the CompatTab toolbar button, activeTab lets the extension read the URL of the current tab so that the requested page can be opened in the compatibility viewer. The extension does not run scripts in the page, read page content, or read URLs from other tabs. It requests no host, history or cookie permissions.
```

### nativeMessaging

```text
nativeMessaging connects the extension to the CompatTab companion app (org.compattab.viewer and its .ie7 through .ie11 profiles) that the user installs on the same Windows PC. The version check sends only the display language. The user sees how the URL is used and clicks "Open with CompatTab" before the first URL is sent. Once confirmation is saved, private IPv4 addresses are sent when the user clicks the toolbar button, and all other addresses need that confirmation each time. The extension resends the starting URL after a confirmed mode change. It also sends tab dimensions, toolbar height, tab visibility, navigation, pop-up and window commands. The app returns its version, available modes, actual document mode, display status, Java plug-in status and the scheme, host and port of the main page for display and user-requested copying. It does not return paths, queries, fragments, pop-up addresses or page content. The extension sends full site URLs only to the local app.
```

## Remote code

Select **No, I am not using remote code**.

```text
All JavaScript used by the extension is included in the package. The Windows app is a separate program that the user downloads and installs. The extension does not download or execute remote scripts.
```

## Data usage

| Dashboard category | Answer | Reason |
| --- | --- | --- |
| Web history | **Yes** | The extension passes the chosen URL to the companion app on the same PC. It holds the main page's origin in memory for display and copies the confirmed origin to the local clipboard only at the user's request. |
| Website content | No | The extension does not read text, images or other content from the page. |
| Authentication information | No | The extension does not read Chrome cookies or saved passwords. A chosen URL may contain a sign-in code, which travels with the full URL to the local app. |
| User activity | No | The extension does not monitor clicks, scrolling or keystrokes on websites. |
| Personally identifiable, health, financial, location and personal communication data | No | The extension does not request or look for these types of data. |

The three certification statements about selling data, unrelated use and creditworthiness match the intended design. Certify them only after checking the final build.

## Privacy notes

- **Document modes.** The extension keeps the starting address in memory for the session when mode switching is available. Switching reopens that address only after confirmation. The choice is not saved.
- **Java.** The Windows viewer checks applet-related markup locally, then checks the 32-bit plug-in registration and file if an applet was detected. Only the status is sent to the extension. The extension has no access to the page markup.
- **Local storage.** The extension saves only `confirmed.v1` with the value `1` in `localStorage` to allow direct opening of private IPv4 addresses. The flag contains no URL, site name, time or identifier. Removing the extension deletes it. Extensions 1.3.0 and 1.4.0 save it only after successfully sending the `open` message to the Windows app for the selected IE mode. A failed or cancelled mode check creates no flag. Versions 1.2.0 and 1.2.1 save it when the user clicks **Open with CompatTab**.
- **Clipboard.** The extension writes to the local clipboard using `navigator.clipboard.writeText` only when the user clicks **Copy site address**. It copies only the main page's last confirmed origin (scheme, host and port) reported by the connected Windows app. The requested address alone does not enable copying. Credentials, paths, queries, fragments and pop-up addresses are excluded. The extension never reads the clipboard. The operating system may retain or sync the copied text depending on its settings.
- **New tab.** **Enter an address in a new tab** opens a blank extension page without carrying over any address or input. Neither copying nor opening the blank tab sends a website request or adds an extension storage record.
- **Return to tab.** This command reuses the same viewer in the original tab. The extension does not resend the URL or read form entries. Extension 1.4.0 still supports Windows app versions 1.2.0, 1.2.1 and 1.3.0. Returning to the tab requires both components to be 1.3.0 or later.
- **Site approval.** With both components at 1.1.5 or later, the Windows app asks before a link or script opens another HTTPS site the user has not yet approved. Switching from HTTP to HTTPS on the same host using the default ports needs no prompt. Approvals stay in memory for that viewer only.
- **Redirects.** CompatTab stops and hides a redirect to a site it could not confirm. The server may already have received the request.
- **Connections.** Websites connect through the Windows IE components. They receive normal connection information and anything the previous page sends in the address or a form. Site approval does not limit page resources or ActiveX controls.
- **Pop-ups.** They are off by default. The user can allow up to four at once for the current session. Pop-up addresses are not sent to the extension.

## Privacy policy URL

https://github.com/godxxy1229/CompatTab/blob/main/PRIVACY.md

Before submitting, open the public notice while signed out. Check that it covers both 1.4.0 components and matches the [v1.4.0 notice](https://github.com/godxxy1229/CompatTab/blob/v1.4.0/PRIVACY.md).

## References

- [Fill out the privacy fields](https://developer.chrome.com/docs/webstore/cws-dashboard-privacy)
- [User data FAQ](https://developer.chrome.com/docs/webstore/program-policies/user-data-faq)
- [Limited Use policy](https://developer.chrome.com/docs/webstore/program-policies/limited-use)
