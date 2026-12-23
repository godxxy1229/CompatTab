# CompatTab 使用指南

[한국어](ko.md) · [English](en.md) · [日本語](ja.md) · **简体中文** · [繁體中文](zh_TW.md)

> **Windows 1.1.4 和扩展程序 1.1.4** · 尚未在 Chrome 应用商店发布。目前可以解压[源码压缩包](https://github.com/godxxy1229/CompatTab/archive/refs/heads/main.zip)，在开发者模式下加载 `extension` 文件夹，然后运行[已签名的安装程序](https://github.com/godxxy1229/CompatTab/releases/download/v1.1.4/CompatTab-Setup.exe)。下方商店安装流程适用于正式上架后。

CompatTab 使用贴合 Chrome 标签页位置的 Windows 查看器，打开需要 Internet Explorer 引擎或 ActiveX 的网站。软件免费，无需注册账号。本软件为非官方工具，与 Microsoft 和 Google 没有关联。

## 使用条件

- 带有 Internet Explorer 组件和 .NET Framework 4.8 或更高版本的 Windows 电脑
- Chrome 116 或更高版本
- 需要另行安装的免费 CompatTab Windows 配套应用
- 网站所需的 **32 位 ActiveX 控件**，请从网站运营机构的官方渠道获取

## 安装

1. 从 Chrome 应用商店添加 **CompatTab**。如需始终显示按钮，请在 Chrome 的扩展程序菜单中将其固定。
2. 打开需要访问的网站，点击 CompatTab 按钮。原标签页会保留。
3. CompatTab 会检查 Windows 配套应用，此时不会发送网址。出现安装页面后，点击**下载 Windows 安装程序**，保存 `CompatTab-Setup.exe`。
4. 右键点击该文件，打开**属性 > 数字签名**。在列表中选择签名并查看详细信息，确认签名有效。如果没有签名或签名无效，请勿运行。
5. 运行安装程序。除非网站需要更旧的文档模式，否则请保持选中 IE11 选项。
6. 返回 CompatTab 标签页后，会自动重新检查连接。如果页面没有变化，请点击**检查连接**。
7. 确认所请求的网站和网址使用说明，然后点击**使用 CompatTab 打开**。只有首次点击此按钮时需要同意，仅此一次。

如需确认文件来自官方，请在下载文件夹中打开 PowerShell，运行 `Get-FileHash .\CompatTab-Setup.exe`。结果应与[发布页面](https://github.com/godxxy1229/CompatTab/releases)上相同版本的 `SHA256SUMS.txt` 中的值一致。

程序仅为当前 Windows 用户安装，位置为 `%LOCALAPPDATA%\Programs\CompatTab`。安装完成后可以删除下载的安装程序。即使签名有效，Windows 也可能对新发布的文件显示警告。

## 打开网站

| 地址 | 点击 CompatTab 按钮后 |
| --- | --- |
| 私有 IPv4 地址（10.x.x.x、172.16～31.x.x、192.168.x.x） | 首次点击**使用 CompatTab 打开**之后，以后会直接打开。 |
| 域名、公网 IP、localhost、IPv6 | 显示地址，并等待您点击**使用 CompatTab 打开**。 |
| Chrome 内部页面或新标签页 | 可以手动输入 HTTP 或 HTTPS 地址。 |

输入地址时如果省略协议，将使用 HTTP 连接。访问 HTTPS 网站时，请输入完整的 `https://` 地址。

CompatTab 不会转移 Chrome 的 Cookie、密码、已填写的表单或 POST 请求。如果网站要求登录，请在查看器中重新登录。

## 使用查看器

- 使用**后退**和**前进**切换页面。**重新打开初始地址**会返回最初打开的地址。
- 工具栏显示已连接的网站和检测到的 IE 文档模式。
- 默认状态为**已阻止弹出窗口**。点击后切换为**已允许弹出窗口**，再重新执行页面操作。最多可同时打开 4 个同源弹出窗口，会话结束后授权失效。
- 点击**独立窗口**可将查看器从标签页中分离。分离后仍与标签页保持连接。
- 点击**结束会话**或关闭 CompatTab 标签页都会关闭查看器，请先保存您的工作。

## 更新

Chrome 会自动更新扩展程序。只要 Windows 配套应用仍然兼容，就可以继续使用。

如果必须更新配套应用，CompatTab 会显示已安装版本和所需版本，并且不会发送网址。请保存工作，关闭所有 CompatTab 标签页和窗口，然后下载并运行新的 `CompatTab-Setup.exe`。版本比较在您的电脑上进行，依据是扩展程序内置的最低版本。

## 故障排除

| 问题 | 解决方法 |
| --- | --- |
| 找不到 Windows 配套应用 | 请在运行 Chrome 的同一 Windows 账户中安装，然后返回标签页点击**检查连接**。 |
| 访问被拒绝 | 如果使用公司电脑，请向管理员确认 Chrome 策略是否允许 CompatTab 扩展程序和本机消息传递主机 `org.compattab.viewer`。重新安装不一定能解决问题。 |
| 配套应用没有响应 | 关闭其他 CompatTab 标签页和窗口，然后点击**重试**。如果仍然无效，请重启 Chrome。问题持续存在时再重新安装。 |
| 显示**连接不兼容** | 请确认扩展程序和 Windows 配套应用来自同一发布版本。预览版应用无法与商店版扩展程序连接。 |
| 安装时提示文件正在使用 | 保存工作，关闭所有 CompatTab 标签页和窗口，然后重新运行安装程序。 |
| 查看器不显示或位置偏移 | 放大 Chrome 窗口，关闭侧边栏和底部面板，或使用**独立窗口**。 |
| ActiveX 无法运行 | 安装网站官方提供的 32 位控件，并检查单位的 Windows 策略。不支持仅有 64 位版本的控件。请勿降低 Windows 安全设置。 |
| 登录时页面跳转被阻止 | 只能跳转到协议、主机和端口均相同的地址。如果网站从 HTTP 转到 HTTPS，请直接打开最终的 HTTPS 地址。不支持跨多个域名的登录。 |
| 弹出窗口无法打开 | 切换为**已允许弹出窗口**后重试。来自其他源的弹出窗口仍会被阻止。 |
| 旧页面在 IE11 模式下显示异常 | 关闭 CompatTab，重新运行安装程序并取消选中 IE11 选项。 |

## 限制与安全

- CompatTab 使用 32 位 Windows WebBrowser 组件，效果可能与 Microsoft Edge 的 IE 模式不同。
- Chrome 的查找、打印、截图及其他扩展程序可能无法在查看器中使用。
- 跳转限制不会隔离网络通信。页面资源、重定向和 ActiveX 控件可能连接其他服务器。
- IE 和 ActiveX 是较旧的技术。请只打开您信任且确实需要的网站。

## 卸载

1. 保存工作，关闭所有 CompatTab 标签页和窗口。
2. 在 Windows **设置 > 应用**中找到 **CompatTab** 并卸载。也可以运行 `CompatTab-Setup.exe` 进行移除。
3. 在 `chrome://extensions` 中移除 CompatTab。已保存的首次确认记录也会一并删除。

ActiveX 控件、Windows 保存的网站数据以及以前安装的 Local IE 均独立存在，不会被移除。

有关网址和本地数据的处理方式，请参阅[隐私说明](../../PRIVACY.md#简体中文)。
