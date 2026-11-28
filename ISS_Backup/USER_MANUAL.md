# CACTUS_GAME_ISS — Basic User Manual

Installer version: **1.0.1**

## 1. What the application does

CACTUS_GAME_ISS watches a source folder and makes one-way backup copies of new or changed files in a destination folder.

Important behavior:

- Files already in the source folder when monitoring starts are treated as the starting point and are not copied automatically.
- New or changed files are copied after monitoring starts.
- Deleting a source file does **not** delete its backup.
- Renaming a source file may create another backup; the previous backup remains.
- Temporary or incomplete download files are ignored until they are complete.

## 2. System requirements

- Windows 10 or Windows 11 (64-bit)
- No internet connection is required for installation.
- No separate .NET installation is required.

## 3. Install the application

1. Save `CACTUS_GAME_ISS.msi` on the Windows computer.
2. Double-click `CACTUS_GAME_ISS.msi`.
3. If Windows displays an **Unknown publisher** warning, continue only if you received the installer from a trusted person.
4. On the setup welcome screen, select **Next**.
5. Keep the suggested installation folder or choose another folder, then select **Next**.
6. Select **Install** and wait while the files are copied.
7. When the completion screen appears, select **Finish**.
8. Open the Windows Start menu, search for **CACTUS_GAME_ISS**, and select it.

The setup wizard installs the application but does not automatically open it. Installation is for the current Windows user and normally does not require administrator access.

### Upgrade an older installation

1. Exit CACTUS_GAME_ISS from the dashboard or notification-area menu.
2. Double-click the new `CACTUS_GAME_ISS.msi`.
3. Complete the setup wizard normally.

Version 1.0.1 automatically replaces version 1.0.0. Saved settings, logs, and existing backup files are retained.

## 4. Open the dashboard

The application opens on the **Cactus Runner** screen.

1. Select the small cactus in the bottom-left corner.
2. Enter the initial player code: **1245**
3. Select **Unlock** or press **Enter**.

The main backup dashboard will appear. The dashboard locks again when the window is hidden or after the selected auto-lock time.

## 5. Set up your backup

1. Beside **Source folder**, select **Browse** and choose the folder to watch. The default source is usually your Windows Downloads folder.
2. Beside **Destination folder**, select **Browse** and choose where backup copies should be stored. This can be another local folder or a normally connected external drive.
3. Choose a **Conflict policy**:
   - **Keep both:** keeps the existing backup and gives the new copy a numbered name. This is the safest general option.
   - **Overwrite only when the source is newer:** replaces the destination copy only when the source file is newer.
   - **Skip existing destination files:** leaves an existing destination file unchanged.
4. Set the **Scan interval**. The default is 60 seconds; valid values are 10 to 86,400 seconds.
5. Optionally enable **Start automatically when I sign in**.
6. Select **Save settings**.

The source and destination must be different folders. One folder must not be inside the other.

## 6. Start and use monitoring

1. Select **Start monitoring**.
2. The status changes to **Monitoring**.
3. Create, download, or change a file in the source folder.
4. Allow the file to finish saving. The application will copy it to the destination while keeping the same relative folder structure.

Use the dashboard controls as follows:

- **Pause monitoring:** stops watching for changes until monitoring is started again.
- **Run backup now:** performs an immediate scan. Monitoring must already be running.
- **Open destination:** opens the selected backup folder in File Explorer.
- **Copy diagnostics:** copies privacy-reduced troubleshooting information to the clipboard. It does not include folder paths or file contents.
- **Save settings:** saves any changes made on the dashboard.
- **Exit:** stops monitoring and closes the application completely.

The **Recent activity** area shows current operations, completed copies, and errors. The status area also shows the current file, last successful backup, pending count, and error count.

## 7. Auto-lock and auto-exit

### Auto-lock dashboard

This returns the dashboard to the Cactus Runner lock screen after inactivity. Monitoring and active backup work continue in the background.

Choose **Off**, 1, 5, 10, or 30 minutes, or enter a custom value from 1 to 1,440 minutes. Then select **Save settings**.

### Auto-stop and exit

This stops monitoring and closes the entire application after inactivity.

Choose **Off**, 1, 5, 10, or 30 minutes, or enter a custom value from 1 to 1,440 minutes. Then select **Save settings**.

## 8. Notification-area behavior

Selecting the normal window close button does not exit the application. It hides the application in the Windows notification area, and monitoring continues.

To reopen it:

1. Find the CACTUS_GAME_ISS icon in the notification area near the clock. You may need to select the up arrow to show hidden icons.
2. Double-click the icon.
3. Unlock the dashboard again with the player code.

To close it completely, select **Exit** on the dashboard or right-click the notification-area icon and select **Exit**.

## 9. Common problems

### New files are not being copied

- Confirm the status says **Monitoring**.
- Confirm the source and destination folders are available.
- Wait for the download or file save to finish.
- Select **Run backup now** to request an immediate scan.
- Check **Recent activity** and the error count.

### Old files were not copied

This is expected. Files already present when monitoring starts are recorded as a baseline and skipped. The application is intended to back up files created or changed after monitoring begins.

### The destination will not open

Reconnect the external drive or network location, then confirm the destination path in the dashboard.

### The dashboard disappeared

The app may still be running in the notification area. Double-click its icon near the Windows clock.

### Setup finished but the application did not open

This is normal. The installer does not launch the application automatically. Open the Windows Start menu, search for **CACTUS_GAME_ISS**, and select the application shortcut.

If the Start-menu shortcut is missing, the application is normally installed at:

```text
%LOCALAPPDATA%\CACTUS_GAME_ISS\CACTUS_GAME_ISS.exe
```

Run the MSI again and use its repair option if the application file or shortcut is missing.

### “CACTUS_GAME_ISS is already running” appears

Only one copy can run at a time. Open the existing copy from the notification area.

### Support needs diagnostic information

Select **Copy diagnostics**, then paste the copied information into a message to the person supporting the application.

## 10. Uninstall

1. Exit CACTUS_GAME_ISS completely.
2. Open Windows **Settings**.
3. Go to **Apps > Installed apps**.
4. Find **CACTUS_GAME_ISS** and select **Uninstall**.

Uninstalling the application does not delete your backup destination or its files. User settings and logs under `%LOCALAPPDATA%\CACTUS_GAME_ISS` are also retained.

## Quick-start checklist

1. Complete the setup wizard and select **Finish**.
2. Open **CACTUS_GAME_ISS** from the Windows Start menu.
3. Select the small cactus and enter **1245**.
4. Choose the source folder.
5. Choose the destination folder.
6. Keep **Keep both** as the conflict policy unless you need another behavior.
7. Select **Save settings**.
8. Select **Start monitoring**.
9. Use **Exit** when you want monitoring to stop completely.
