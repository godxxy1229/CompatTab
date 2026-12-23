# Chrome Web Store privacy answers

Draft answers for the **Privacy practices** tab, based on extension 1.1.3 and companion 1.1.3. The person submitting the item must compare them with the final build before certifying them. Keep this file, the extension notice and [PRIVACY.md](../../PRIVACY.md) consistent.

## Single purpose

```text
CompatTab opens a user-selected HTTP or HTTPS page that requires the Internet Explorer engine or 32-bit ActiveX in a Windows viewer aligned with a Chrome tab, and controls that viewer from the tab. It requires the free CompatTab companion app for Windows.
```

## Permission justifications

### activeTab

```text
When the user clicks the CompatTab toolbar button, activeTab lets the extension read the URL of the current tab so that the requested page can be opened in the compatibility viewer. The extension does not run scripts in the page, read page content, or access tabs the user has not selected. It requests no host, history or cookie permissions.
```

### nativeMessaging

```text
Chrome cannot render Internet Explorer or ActiveX content. nativeMessaging connects the extension to the CompatTab companion app (org.compattab.viewer) that the user installs on the same Windows PC. The extension first checks the app version without sending a URL. The first URL is sent only after the user clicks "Open with CompatTab" on a screen that explains how the address is used. Later, private IPv4 addresses are sent when the user clicks the toolbar button, and all other addresses need that confirmation each time. The extension also sends viewer size, tab visibility, navigation, pop-up and window commands. The app returns its version, document mode and display status. URLs are not sent to a developer server.
```

## Remote code

Select **No, I am not using remote code**.

```text
All JavaScript used by the extension is included in the package. The Windows app is a separate program that the user downloads and installs. The extension does not download or execute remote scripts.
```

## Local storage

The extension saves one item in its own `localStorage`. The name is `confirmed.v1` and the only value written is `1`. It is written when the user clicks **Open with CompatTab** and lets later private IPv4 addresses open directly. It holds no URL, site name, time or identifier, stays on the PC and is deleted when the extension is removed. The extension does not use the `storage` permission.

There is one agreement step. It appears after the Windows app has been found and is compatible, on the same screen as the open button. The installation and download screen does not ask for agreement because no URL is sent at that stage.

## Data usage

| Dashboard category | Proposed answer | Reason |
| --- | --- | --- |
| Web history | **Yes** | The extension handles the URL of a page the user chooses to open. The URL stays on the PC and is passed only to the companion app, but it is still user data that should be disclosed. |
| Website content | No | The extension does not read text, images or other content from the page. |
| Authentication information | No | The extension does not read or transfer cookies, passwords or sign-in data. A URL can contain a sign-in code, and the privacy notice warns about this. |
| User activity | No | The extension does not monitor clicks, scrolling or keystrokes on websites. |
| Personally identifiable, health, financial, location and personal communication data | No | The extension does not request or look for these types of data. |

The three certification statements about selling data, unrelated use and creditworthiness match the intended design. Certify them only after checking the release build.

## Privacy policy URL

Check [the public notice](https://github.com/godxxy1229/CompatTab/blob/main/PRIVACY.md) while signed out before submitting. The source copy lives in [PRIVACY.md](../../PRIVACY.md).

## References

- [Fill out the privacy fields](https://developer.chrome.com/docs/webstore/cws-dashboard-privacy)
- [User data FAQ](https://developer.chrome.com/docs/webstore/program-policies/user-data-faq)
- [Limited Use policy](https://developer.chrome.com/docs/webstore/program-policies/limited-use)
