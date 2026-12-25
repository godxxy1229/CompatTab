# Chrome Web Store privacy answers

Answers for the **Privacy practices** tab, based on extension 1.2.1 and Windows app 1.2.1. The person submitting the item must compare them with the final build before certifying them. Keep this file, the extension notice and [PRIVACY.md](../../PRIVACY.md) consistent.

## Single purpose

```text
CompatTab opens a user-selected HTTP or HTTPS page that requires the Internet Explorer engine or 32-bit ActiveX in a Windows viewer aligned with a Chrome tab, and controls that viewer from the tab. It requires the free CompatTab companion app for Windows.
```

## Permission justifications

Version 1.2.1 requests the same two permissions as 1.2.0. Navigation between sites takes place in the Windows viewer, so it needs no further Chrome access.

### activeTab

```text
When the user clicks the CompatTab toolbar button, activeTab lets the extension read the URL of the current tab so that the requested page can be opened in the compatibility viewer. The extension does not run scripts in the page, read page content, or access tabs the user has not selected. It requests no host, history or cookie permissions.
```

### nativeMessaging

```text
Chrome cannot render Internet Explorer or ActiveX content. nativeMessaging connects the extension to the CompatTab companion app (org.compattab.viewer and its .ie7 through .ie11 profiles) that the user installs on the same Windows PC. The extension first checks the app version and sends only its display language. The first URL is sent only after the user clicks "Open with CompatTab" on a screen that explains how the address is used. Later, private IPv4 addresses are sent when the user clicks the toolbar button, and all other addresses need that confirmation each time. The extension also sends the original address when a mode change is confirmed, viewer size, tab visibility, navigation, pop-up and window commands. The app returns its version, available modes, actual document mode, display status, Java plug-in status and the scheme, host and port of the main page so the tab can show the current site. It does not return new paths, queries or page content. URLs are not sent to a developer server.
```

## Remote code

Select **No, I am not using remote code**.

```text
All JavaScript used by the extension is included in the package. The Windows app is a separate program that the user downloads and installs. The extension does not download or execute remote scripts.
```

## Data usage

| Dashboard category | Answer | Reason |
| --- | --- | --- |
| Web history | **Yes** | The extension handles the URL the user chooses to open and passes it to the companion app on the same PC. It also receives the scheme, host and port of the main page in the viewer and keeps them in memory only for display. |
| Website content | No | The extension does not read text, images or other content from the page. |
| Authentication information | No | The extension does not read or transfer cookies, passwords or sign-in data. A URL can contain a sign-in code, and the privacy notice warns about this. |
| User activity | No | The extension does not monitor clicks, scrolling or keystrokes on websites. |
| Personally identifiable, health, financial, location and personal communication data | No | The extension does not request or look for these types of data. |

The three certification statements about selling data, unrelated use and creditworthiness match the intended design. Certify them only after checking the final build.

## Privacy notes

- **Document modes.** The extension keeps the starting address in memory for the session when mode switching is available. Switching reopens that address only after confirmation. The choice is not saved.
- **Java.** The Windows viewer checks applet-related markup locally, then checks the 32-bit plug-in registration if an applet was detected. Only the status is sent to the extension. The extension has no access to the page markup.

- **Local storage.** The extension saves one item in its own `localStorage`. The name is `confirmed.v1` and the only value is `1`. It is written when the user clicks **Open with CompatTab** and lets later private IPv4 addresses open directly. It holds no URL, site name, time or identifier, and it is deleted when the extension is removed.
- **Site approval.** When a page leads to another HTTPS site, the Windows app shows the site and asks. This works only when the extension and the Windows app both support it, starting with 1.1.5. The answer stays in memory for that viewer and is never saved.
- **Redirects.** CompatTab stops and hides a redirect to a site it could not confirm. The server may already have received the request.
- **Connections.** Websites connect through the Windows IE components. They receive normal connection information and anything the previous page sends in the address or a form. Site approval does not limit page resources or ActiveX controls.
- **Pop-ups.** They are off by default. The user can allow up to four at once for the current session. Pop-up addresses are not sent to the extension.

## Privacy policy URL

https://github.com/godxxy1229/CompatTab/blob/main/PRIVACY.md

Before submitting, open the public notice while signed out and check that it covers 1.2.1 as a released version. The source copy lives in [PRIVACY.md](../../PRIVACY.md).

## References

- [Fill out the privacy fields](https://developer.chrome.com/docs/webstore/cws-dashboard-privacy)
- [User data FAQ](https://developer.chrome.com/docs/webstore/program-policies/user-data-faq)
- [Limited Use policy](https://developer.chrome.com/docs/webstore/program-policies/limited-use)
