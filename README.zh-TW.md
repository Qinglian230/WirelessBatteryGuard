# WirelessBatteryGuard

Windows 無線裝置低電量提醒工具，先從 Logitech 開始，保留可擴充的讀取來源架構。

**目前是 v0.1.1 早期預覽版，並非所有 Logitech 裝置都已相容。**

## 功能

- 直接查詢支援 HID++ 2.0 電池功能 `0x1004`／`0x1000` 的 Logitech 裝置，這條讀取方式不需要 G HUB。
- G HUB 備援會自動辨識多款裝置的 `battery/<型號>/percentage` 欄位，不再只認得 G502 X PLUS。
- 保留 Xbox／Windows 搖桿的電量讀取。
- 預設剩 10% 時通知：右上角小型半透明底色、清楚白字、不搶操作焦點、滑鼠可點穿，10 秒自動消失。
- 同一段低電量期間只有第一次響一聲；每 5 分鐘的後續提醒無聲。斷線或資料失效不會重新啟用音效。
- 系統匣「設定」可調整門檻、不透明度、顯示時間、音效及登入啟動。
- 無遙測、無連網功能，不安裝驅動、不需要管理員權限。

## 下載與執行

從 [Releases](https://github.com/Qinglian230/WirelessBatteryGuard/releases) 下載 Windows x64 ZIP、解壓縮後執行 `WirelessBatteryGuard.exe`，旁邊保留 `.exe.config`。如果尚無版本，請使用原始碼建置。

需要 Windows 10/11 x64 與 .NET Framework 4.8；不是 .NET 8 程式。目前執行檔沒有數位簽章。

圖示可能在工作列右下角的隱藏圖示中，雙擊可查看裝置電量及資料來源。登入啟動預設不勾選，啟用後請保留程式所在位置。遊戲獨佔全螢幕可能蓋住通知；想看到提示時使用無邊框全螢幕。聲音依 Windows 音量與播放裝置而定。

## 不必等到 10%：使用模擬測試

在系統匣圖示按右鍵 → **「模擬低電量測試…」**，不必連接裝置。

1. 保持預設的模擬電量，按 **「送出模擬電量」**，就能看到明確標示 **【測試】** 的半透明通知。音效有啟用時，首次只響一聲；也能取消測試音效。
2. 按 **「跳到下次提醒」**，不用等五分鐘，即可測試後續無聲通知。快轉只作用於模擬時間。
3. 改成高於門檻、勾選「模擬充電中」或「模擬資料過期」，可檢查不應通知的情境；結果區會說明原因。
4. 勾選「同時測試滑鼠＋鍵盤」測試多裝置，或按「重新開始測試」再次測試首次音效。

模擬採用與實際監測相同的提醒判斷，但有獨立紀錄，不會改變真實電量、已儲存設定或真實通知次數。這能驗證提示效果，不能取代各型號實機相容性測試。

也可直接執行 `WirelessBatteryGuard.exe --test-alert`，只開啟測試視窗；此獨立測試程序不做硬體監控，測完請正常啟動程式進行監測。

## 實測與限制

- **G502 X PLUS＋LIGHTSPEED**：本機已直接從 HID++ `0x1004` 讀到 58%，G HUB 備援也已實測。
- 其他 HID++ `0x1004`、`0x1000` 型號：程式已實作協定，仍需要各型號實測。`0x1000` 可能只有粗略等級。
- 其他 G HUB 型號：已用多裝置模擬資料驗證通用解析，仍需要實機驗證。
- Xbox／Windows 搖桿：沿用原工具使用的介面，此公開版本仍待搖桿實測。
- 電壓型 `0x1001`、HID++ 1.0、Centurion 耳機、Options+ 快取、標準藍牙電池服務：這版尚未支援。

G HUB 快取不一定能確認目前是否連線或充電；只視為「最近回報」。超過 30 分鐘的資料仍可顯示，但不觸發通知。G HUB 的型號欄位無法區分兩台同型號實體裝置。直接 HID++ 有提供充電狀態時，充電期間不提醒。

裝置／接收器睡眠時可能暫時讀不到，請喚醒後用「立即重新讀取」。接收器插槽、USB 埠變更可能改變識別；搖桿以列舉插槽識別。完整資訊見 [相容性清單](docs/COMPATIBILITY.md)。

## 自行建置

```powershell
.\build.ps1 -Test
.\package.ps1
```

使用 Windows 內建 .NET Framework C# 編譯器，不需要額外 NuGet 套件。編譯成功後位於 `artifacts`。若系統缺少 OS WinRT 中繼資料，需安裝 Windows SDK 提供 union metadata。

設定與最近狀態儲存在 `%LOCALAPPDATA%\WirelessBatteryGuard`。取消自動啟動：系統匣「設定」取消勾選；退出後即可移除程式資料夾。若要清除個人設定，可自行刪除上述 LocalAppData 資料夾。

## 版本紀錄與發布

- [CHANGELOG.md](CHANGELOG.md)：所有版本的累積更新紀錄，尚未發布的變更放在 Unreleased。
- `releases/版本號.md`：每一版各自的更新說明，舊版不覆寫。
- [GitHub Releases](https://github.com/Qinglian230/WirelessBatteryGuard/releases)：正式發布後，每版都有獨立 ZIP、SHA-256 校驗碼及對應程式碼標籤。
- `VERSION` 統一管理版本號，避免程式顯示版本與下載檔名不一致。

下次先準備實際更新內容，執行 `prepare-release.ps1 -Version 0.1.2 -NotesFile 更新說明檔路徑`，檢查並建置。再執行 `request-release.ps1`，將產生的 `releases/publish-request.json` 提交並推送到 main，GitHub 就會建置、測試並發布下載。也可用 **Actions → Publish version → Run workflow**。流程會拒絕覆寫已發布版本；舊版仍可從 Releases 查閱與下載。

目前 0.1.0 紀錄的是原始碼預覽版，需成功執行發布流程後，才會有 GitHub Release 下載。完整步驟見 [發布說明](docs/RELEASING.md)。

## 協助測試

請使用 GitHub 的裝置相容性回報範本，提供型號、連線方式、顯示電量、充電／斷線行為。不要上傳原始 G HUB 資料庫、序號、完整 HID 路徑或帳號資料。模擬測試通過不等於實體裝置已驗證。

[MIT 授權](LICENSE)。本專案與 Logitech、Microsoft 沒有隸屬或背書關係。
