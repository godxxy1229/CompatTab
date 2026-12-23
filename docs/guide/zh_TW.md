# CompatTab 使用指南

[한국어](ko.md) · [English](en.md) · [日本語](ja.md) · [简体中文](zh_CN.md) · **繁體中文**

> **Windows 1.1.4 與擴充功能 1.1.4** · 尚未在 Chrome 線上應用程式商店發布。目前可以解壓縮[原始碼](https://github.com/godxxy1229/CompatTab/archive/refs/heads/main.zip)，以開發人員模式載入 `extension` 資料夾，再執行[已簽署的安裝程式](https://github.com/godxxy1229/CompatTab/releases/download/v1.1.4/CompatTab-Setup.exe)。下方商店安裝流程適用於正式上架後。

CompatTab 使用貼合 Chrome 分頁位置的 Windows 檢視器，開啟需要 Internet Explorer 引擎或 ActiveX 的網站。軟體免費，不需要註冊帳號。本軟體為非官方工具，與 Microsoft 和 Google 沒有關聯。

## 使用條件

- 具備 Internet Explorer 元件和 .NET Framework 4.8 以上版本的 Windows 電腦
- Chrome 116 以上版本
- 需要另外安裝的免費 CompatTab Windows 配套應用程式
- 網站所需的 **32 位元 ActiveX 控制項**，請從網站營運單位的官方管道取得

## 安裝

1. 從 Chrome 線上應用程式商店新增 **CompatTab**。如要一直顯示按鈕，請在 Chrome 的擴充功能選單中將其固定。
2. 開啟需要使用的網站，按一下 CompatTab 按鈕。原本的分頁會保留。
3. CompatTab 會檢查 Windows 配套應用程式，此時不會傳送網址。出現安裝畫面後，按一下**下載 Windows 安裝程式**，儲存 `CompatTab-Setup.exe`。
4. 在檔案上按一下滑鼠右鍵，開啟**內容 > 數位簽章**。在清單中選取簽章並檢視詳細資料，確認簽章有效。如果沒有簽章或簽章無效，請勿執行。
5. 執行安裝程式。除非網站需要較舊的文件模式，否則請保持勾選 IE11 選項。
6. 返回 CompatTab 分頁後，會自動重新檢查連線。如果畫面沒有變化，請按一下**檢查連線**。
7. 確認要求開啟的網站和網址使用說明，然後按一下**使用 CompatTab 開啟**。只有第一次按下此按鈕時需要同意，僅此一次。

如需確認檔案來自官方，請在下載資料夾中開啟 PowerShell，執行 `Get-FileHash .\CompatTab-Setup.exe`。結果應與[發布頁面](https://github.com/godxxy1229/CompatTab/releases)上相同版本的 `SHA256SUMS.txt` 中的值一致。

程式只會為目前的 Windows 使用者安裝，位置為 `%LOCALAPPDATA%\Programs\CompatTab`。安裝完成後可以刪除下載的安裝程式。即使簽章有效，Windows 仍可能對新發布的檔案顯示警告。

## 開啟網站

| 網址 | 按一下 CompatTab 按鈕後 |
| --- | --- |
| 私人 IPv4 位址（10.x.x.x、172.16～31.x.x、192.168.x.x） | 第一次按下**使用 CompatTab 開啟**之後，之後會直接開啟。 |
| 網域名稱、公用 IP、localhost、IPv6 | 顯示網址，並等待您按一下**使用 CompatTab 開啟**。 |
| Chrome 內部頁面或新分頁 | 可以自行輸入 HTTP 或 HTTPS 網址。 |

輸入網址時如果省略通訊協定，會使用 HTTP 連線。開啟 HTTPS 網站時，請輸入完整的 `https://` 網址。

CompatTab 不會轉移 Chrome 的 Cookie、密碼、已填寫的表單或 POST 要求。如果網站要求登入，請在檢視器中重新登入。

## 使用檢視器

- 使用**上一頁**和**下一頁**切換頁面。**重新開啟原始網址**會回到最初開啟的網址。
- 工具列會顯示已連線的網站和偵測到的 IE 文件模式。
- 預設狀態為**已封鎖彈出式視窗**。按一下即可切換為**已允許彈出式視窗**，再重新執行頁面上的操作。最多可同時開啟 4 個相同來源的彈出式視窗，工作階段結束後即失效。
- 按一下**獨立視窗**可將檢視器與分頁分離。分離後仍與分頁保持連線。
- 按一下**結束工作階段**或關閉 CompatTab 分頁都會關閉檢視器，請先儲存您的工作。

## 更新

Chrome 會自動更新擴充功能。只要 Windows 配套應用程式仍然相容，就可以繼續使用。

如果必須更新配套應用程式，CompatTab 會顯示已安裝版本和所需版本，並且不會傳送網址。請儲存工作，關閉所有 CompatTab 分頁和視窗，然後下載並執行新的 `CompatTab-Setup.exe`。版本比較會在您的電腦上進行，依據是擴充功能內建的最低版本。

## 疑難排解

| 問題 | 解決方法 |
| --- | --- |
| 找不到 Windows 配套應用程式 | 請在執行 Chrome 的同一個 Windows 帳戶中安裝，然後返回分頁按一下**檢查連線**。 |
| 存取遭拒 | 如果使用公司電腦，請向管理員確認 Chrome 政策是否允許 CompatTab 擴充功能和原生訊息主機 `org.compattab.viewer`。重新安裝不一定能解決問題。 |
| 配套應用程式沒有回應 | 關閉其他 CompatTab 分頁和視窗，然後按一下**再試一次**。如果仍然無效，請重新啟動 Chrome。問題持續發生時再重新安裝。 |
| 顯示**連線不相容** | 請確認擴充功能和 Windows 配套應用程式來自相同的發布版本。預覽版應用程式無法與商店版擴充功能連線。 |
| 安裝時顯示檔案正在使用中 | 儲存工作，關閉所有 CompatTab 分頁和視窗，然後再次執行安裝程式。 |
| 檢視器沒有顯示或位置偏移 | 放大 Chrome 視窗，關閉側邊面板和底部面板，或使用**獨立視窗**。 |
| ActiveX 無法執行 | 安裝網站官方提供的 32 位元控制項，並檢查組織的 Windows 原則。不支援只有 64 位元版本的控制項。請勿降低 Windows 安全性設定。 |
| 登入時頁面移動遭到封鎖 | 只能移動到通訊協定、主機和連接埠都相同的網址。如果網站從 HTTP 轉到 HTTPS，請直接開啟最終的 HTTPS 網址。不支援跨多個網域的登入。 |
| 彈出式視窗無法開啟 | 切換為**已允許彈出式視窗**後再試一次。來自其他來源的彈出式視窗仍會遭到封鎖。 |
| 舊頁面在 IE11 模式下顯示異常 | 關閉 CompatTab，再次執行安裝程式並取消勾選 IE11 選項。 |

## 限制與安全

- CompatTab 使用 32 位元 Windows WebBrowser 元件，結果可能與 Microsoft Edge 的 IE 模式不同。
- Chrome 的尋找、列印、擷取畫面及其他擴充功能可能無法在檢視器中使用。
- 移動限制不會隔離網路通訊。頁面資源、重新導向和 ActiveX 控制項可能連線至其他伺服器。
- IE 和 ActiveX 是較舊的技術。請只開啟您信任且確實需要的網站。

## 解除安裝

1. 儲存工作，關閉所有 CompatTab 分頁和視窗。
2. 在 Windows **設定 > 應用程式**中找到 **CompatTab** 並解除安裝。也可以執行 `CompatTab-Setup.exe` 進行移除。
3. 在 `chrome://extensions` 中移除 CompatTab。已儲存的首次確認紀錄也會一併刪除。

ActiveX 控制項、Windows 儲存的網站資料，以及先前安裝的 Local IE 都是獨立項目，不會遭到移除。

網址和本機資料的處理方式請參閱[隱私權說明](../../PRIVACY.md#繁體中文)。
