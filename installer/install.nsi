; Independent Rime stellae installation script
!include stellae_identity.nsh
!include FileFunc.nsh
!include LogicLib.nsh
!define MUI_CUSTOMFUNCTION_ABORT StellaeUserAbort
!include MUI2.nsh
!include x64.nsh
!include winVer.nsh

Unicode true
Var ProfilePolicyPowerShell
Var LearningNeedsMigration
Var LearningPrepared
Var LearningMutexHandle
Var LearningEngineDirectory
Var PreviousInstallRoot
Var DlcNeedsMigration
Var DlcPrepared
Var UserDataDeployed
!ifdef STELLAE_BUNDLE
Var BundleTraceFile
!endif
!ifdef STELLAE_FONT_DLC
Var FreshFontProfile
Var ResumeInitialFont
Var InstallCjkFont
Var InstallLatinFont
Var InstallMathFont
Var OptionalFontZip
!endif
!macro BundleTrace TEXT
!ifdef STELLAE_BUNDLE
  Push $R8
  ${If} $BundleTraceFile != ""
    FileOpen $R8 "$BundleTraceFile" a
    FileSeek $R8 0 END
    FileWrite $R8 "${TEXT}$\r$\n"
    FileClose $R8
  ${EndIf}
  Pop $R8
!endif
!macroend

;--------------------------------
; General

!ifndef WEASEL_VERSION
!define WEASEL_VERSION 0.1.0
!endif

!ifndef WEASEL_BUILD
!define WEASEL_BUILD 0
!endif

!define WEASEL_ROOT $INSTDIR
!define REG_UNINST_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\${STELLAE_NAMESPACE}"

; The name of the installer
!ifdef STELLAE_BUNDLE
!ifdef STELLAE_STANDARD
Name "${STELLAE_DISPLAY_ZH} Standard ${BUNDLE_VERSION}"
!else
Name "${STELLAE_DISPLAY_ZH} Mini ${BUNDLE_VERSION}"
!endif
!else
Name "${STELLAE_DISPLAY_ZH} ${WEASEL_VERSION}"
!endif

; The file to write
!ifdef STELLAE_BUNDLE
!ifdef STELLAE_STANDARD
OutFile "archives\stellae-${BUNDLE_VERSION}-standard-installer.exe"
!else
OutFile "archives\stellae-${BUNDLE_VERSION}-installer.exe"
!endif
!else
OutFile "archives\${STELLAE_BINARY_BASE}-${PRODUCT_VERSION}-installer.exe"
!endif

VIProductVersion "${WEASEL_VERSION}.${WEASEL_BUILD}"
VIAddVersionKey /LANG=2052 "ProductName" "${STELLAE_DISPLAY_ZH}"
VIAddVersionKey /LANG=2052 "Comments" "Powered by RIME | 中州韻輸入法引擎"
VIAddVersionKey /LANG=2052 "CompanyName" "${STELLAE_PRODUCT_NAME} contributors"
VIAddVersionKey /LANG=2052 "LegalCopyright" "Copyleft RIME Developers"
VIAddVersionKey /LANG=2052 "FileDescription" "${STELLAE_DISPLAY_ZH}輸入法"
VIAddVersionKey /LANG=2052 "FileVersion" "${WEASEL_VERSION}"

!define MUI_ICON ..\resource\weasel.ico
SetCompressor /SOLID lzma


; Request application privileges for Windows Vista
RequestExecutionLevel admin

;--------------------------------

; Pages

!insertmacro MUI_PAGE_LICENSE "LICENSE.txt"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!ifdef STELLAE_BUNDLE
!define MUI_FINISHPAGE_TEXT "$(BUNDLE_READY)"
!else
!define MUI_FINISHPAGE_TEXT "$(NO_SCHEMAS)"
!endif
!define MUI_FINISHPAGE_RUN
!define MUI_FINISHPAGE_RUN_TEXT "$(OPEN_USER_FOLDER)"
!define MUI_FINISHPAGE_RUN_FUNCTION OpenUserFolder
!define MUI_FINISHPAGE_RUN_NOTCHECKED
!define MUI_FINISHPAGE_SHOWREADME "$INSTDIR\README.txt"
!define MUI_FINISHPAGE_SHOWREADME_NOTCHECKED
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_UNPAGE_FINISH

;--------------------------------

; Languages

!insertmacro MUI_LANGUAGE "TradChinese"
LangString NO_SCHEMAS ${LANG_TRADCHINESE} "本安裝包未附輸入方案. 請添加自己的方案後重新部署. 安裝不會自動下載方案或搬入其他輸入法資料."
!ifdef STELLAE_BUNDLE
LangString BUNDLE_READY ${LANG_TRADCHINESE} "已安裝墨芯方案. 既有使用者配置優先並保持原樣. 若新功能未出現, 請查看程式資料夾的 scheme-status.json 及使用說明."
!endif
LangString OPEN_USER_FOLDER ${LANG_TRADCHINESE} "打開使用者資料夾"
LangString DISPLAYNAME ${LANG_TRADCHINESE} "${STELLAE_DISPLAY_ZH}輸入法"
LangString LNKFORMANUAL ${LANG_TRADCHINESE} "【${STELLAE_DISPLAY_ZH}】說明書"
LangString LNKFORSETTING ${LANG_TRADCHINESE} "墨芯設定中心"
LangString LNKFORDICT ${LANG_TRADCHINESE} "【${STELLAE_DISPLAY_ZH}】用戶詞典管理"
LangString LNKFORSYNC ${LANG_TRADCHINESE} "【${STELLAE_DISPLAY_ZH}】用戶資料同步"
LangString LNKFORDEPLOY ${LANG_TRADCHINESE} "【${STELLAE_DISPLAY_ZH}】重新部署"
LangString LNKFORSERVER ${LANG_TRADCHINESE} "${STELLAE_DISPLAY_ZH}算法服務"
LangString LNKFORUSERFOLDER ${LANG_TRADCHINESE} "【${STELLAE_DISPLAY_ZH}】用戶文件夾"
LangString LNKFORAPPFOLDER ${LANG_TRADCHINESE} "【${STELLAE_DISPLAY_ZH}】程序文件夾"
LangString LNKFORUNINSTALL ${LANG_TRADCHINESE} "卸載${STELLAE_DISPLAY_ZH}"
LangString CONFIRMATION ${LANG_TRADCHINESE} "按確定繼續升級${STELLAE_DISPLAY_ZH}. 選好安裝目錄後, 按安裝即可替換現有版本."
LangString SYSTEMVERSIONNOTOK ${LANG_TRADCHINESE} "您的系统不被支持，最低系統要求:Windows 8.1!"

!insertmacro MUI_LANGUAGE "SimpChinese"
LangString NO_SCHEMAS ${LANG_SIMPCHINESE} "本安装包未附输入方案. 请添加自己的方案后重新部署. 安装不会自动下载方案或搬入其他输入法资料."
!ifdef STELLAE_BUNDLE
LangString BUNDLE_READY ${LANG_SIMPCHINESE} "已安装墨芯方案. 已有用户配置优先并保持原样. 若新功能未出现, 请查看程序文件夹的 scheme-status.json 及使用说明."
!endif
LangString OPEN_USER_FOLDER ${LANG_SIMPCHINESE} "打开用户文件夹"
LangString DISPLAYNAME ${LANG_SIMPCHINESE} "${STELLAE_DISPLAY_ZH}输入法"
LangString LNKFORMANUAL ${LANG_SIMPCHINESE} "【${STELLAE_DISPLAY_ZH}】说明书"
LangString LNKFORSETTING ${LANG_SIMPCHINESE} "墨芯设置中心"
LangString LNKFORDICT ${LANG_SIMPCHINESE} "【${STELLAE_DISPLAY_ZH}】用户词典管理"
LangString LNKFORSYNC ${LANG_SIMPCHINESE} "【${STELLAE_DISPLAY_ZH}】用户资料同步"
LangString LNKFORDEPLOY ${LANG_SIMPCHINESE} "【${STELLAE_DISPLAY_ZH}】重新部署"
LangString LNKFORSERVER ${LANG_SIMPCHINESE} "${STELLAE_DISPLAY_ZH}算法服务"
LangString LNKFORUSERFOLDER ${LANG_SIMPCHINESE} "【${STELLAE_DISPLAY_ZH}】用户文件夹"
LangString LNKFORAPPFOLDER ${LANG_SIMPCHINESE} "【${STELLAE_DISPLAY_ZH}】程序文件夹"
LangString LNKFORUNINSTALL ${LANG_SIMPCHINESE} "卸载${STELLAE_DISPLAY_ZH}"
LangString CONFIRMATION ${LANG_SIMPCHINESE} "按确定继续升级${STELLAE_DISPLAY_ZH}. 选好安装目录后, 按安装即可替换现有版本."
LangString SYSTEMVERSIONNOTOK ${LANG_SIMPCHINESE} "您的系統不被支持，最低系统要求:Windows 8.1!"

!insertmacro MUI_LANGUAGE "English"
LangString NO_SCHEMAS ${LANG_ENGLISH} "No input schemes are bundled. Add your own scheme, then deploy. Installation does not download schemes or copy data from other input methods."
!ifdef STELLAE_BUNDLE
LangString BUNDLE_READY ${LANG_ENGLISH} "Stellae schemes are installed. Existing user configuration takes precedence and is preserved. If new features do not appear, see scheme-status.json in the program folder and the user guide."
!endif
LangString OPEN_USER_FOLDER ${LANG_ENGLISH} "Open the user folder"
LangString DISPLAYNAME ${LANG_ENGLISH} "${STELLAE_PRODUCT_NAME}"
LangString LNKFORMANUAL ${LANG_ENGLISH} "${STELLAE_PRODUCT_NAME} Manual"
LangString LNKFORSETTING ${LANG_ENGLISH} "Stellae Settings"
LangString LNKFORDICT ${LANG_ENGLISH} "${STELLAE_PRODUCT_NAME} Dictionary Manager"
LangString LNKFORSYNC ${LANG_ENGLISH} "${STELLAE_PRODUCT_NAME} Sync User Profile"
LangString LNKFORDEPLOY ${LANG_ENGLISH} "${STELLAE_PRODUCT_NAME} Deploy"
LangString LNKFORSERVER ${LANG_ENGLISH} "${STELLAE_PRODUCT_NAME} Server"
LangString LNKFORUSERFOLDER ${LANG_ENGLISH} "${STELLAE_PRODUCT_NAME} User Folder"
LangString LNKFORAPPFOLDER ${LANG_ENGLISH} "${STELLAE_PRODUCT_NAME} App Folder"
LangString LNKFORUNINSTALL ${LANG_ENGLISH} "Uninstall ${STELLAE_PRODUCT_NAME}"
LangString CONFIRMATION ${LANG_ENGLISH} "Press OK to continue upgrading ${STELLAE_PRODUCT_NAME}. After choosing the installation folder, select Install to replace the current version."
LangString SYSTEMVERSIONNOTOK ${LANG_ENGLISH} "Your system not supported, minimium system required: Windows 8.1!"

;--------------------------------

Function ReleaseLearningGuard
  ${If} $LearningMutexHandle != "0"
  ${AndIf} $LearningMutexHandle != ""
    System::Call 'kernel32::CloseHandle(p $LearningMutexHandle) i.r8'
    StrCpy $LearningMutexHandle "0"
  ${EndIf}
FunctionEnd

Function PrepareUserDataUpgrade
  ${If} $LearningNeedsMigration == "1"
  ${AndIf} $LearningPrepared != "1"
    ClearErrors
    ExecWait '"$ProfilePolicyPowerShell" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$PLUGINSDIR\profile-policy\LearningStore.ps1" -Action Prepare -EngineDirectory "$LearningEngineDirectory" -WorkDirectory "$PLUGINSDIR\learning-upgrade" -ReportFile "$PLUGINSDIR\profile-policy\learning-prepared.json"' $R4
    ${If} ${Errors}
      Call ReleaseLearningGuard
      Abort "The previous learning stores could not be prepared. Their original files were preserved."
    ${EndIf}
    ${If} $R4 != 0
      Call ReleaseLearningGuard
      Abort "The previous learning stores could not be prepared. Their original files were preserved."
    ${EndIf}
    StrCpy $LearningPrepared "1"
  ${EndIf}
  ${If} $DlcNeedsMigration == "1"
  ${AndIf} $DlcPrepared != "1"
    ClearErrors
    ExecWait '"$ProfilePolicyPowerShell" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$PLUGINSDIR\profile-policy\DlcNamespace.ps1" -Action Prepare -StateFile "$PLUGINSDIR\dlc-upgrade-state.json"' $R4
    ${If} ${Errors}
      Call ReleaseLearningGuard
      Abort "The retained DLC could not be prepared. Original module contents were preserved."
    ${EndIf}
    ${If} $R4 != 0
      Call ReleaseLearningGuard
      Abort "The retained DLC could not be prepared. Original module contents were preserved."
    ${EndIf}
    StrCpy $DlcPrepared "1"
  ${EndIf}
FunctionEnd

Function .onInstFailed
  Call RollbackUserDataUpgrade
  Call ReleaseLearningGuard
FunctionEnd

Function StellaeUserAbort
  Call RollbackUserDataUpgrade
  Call ReleaseLearningGuard
FunctionEnd

Function RollbackUserDataUpgrade
  ; Helpers remove only their own unchanged new copies. Retired originals or
  ; user edits prevent automatic rollback and remain available for recovery.
  ${If} $UserDataDeployed == "1"
    Return
  ${EndIf}
  ${If} $LearningPrepared == "1"
    ExecWait '"$ProfilePolicyPowerShell" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$PLUGINSDIR\profile-policy\LearningStore.ps1" -Action Rollback -EngineDirectory "$LearningEngineDirectory" -WorkDirectory "$PLUGINSDIR\learning-upgrade" -ReportFile "$PLUGINSDIR\profile-policy\learning-rollback.json"' $R9
    !insertmacro BundleTrace "learning-rollback exit=$R9"
  ${EndIf}
  ${If} $DlcPrepared == "1"
    ExecWait '"$ProfilePolicyPowerShell" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$PLUGINSDIR\profile-policy\DlcNamespace.ps1" -Action Rollback -StateFile "$PLUGINSDIR\dlc-upgrade-state.json"' $R9
    !insertmacro BundleTrace "dlc-rollback exit=$R9"
  ${EndIf}
FunctionEnd

Function .onInit
  StrCpy $LearningNeedsMigration "0"
  StrCpy $LearningPrepared "0"
  StrCpy $LearningMutexHandle "0"
  StrCpy $DlcNeedsMigration "0"
  StrCpy $DlcPrepared "0"
  StrCpy $UserDataDeployed "0"
!ifdef STELLAE_X64_BACKEND
  ${IfNot} ${IsNativeAMD64}
    Abort "This bundle requires x64 Windows. It includes compatibility clients for 32-bit applications."
  ${EndIf}
!endif
!ifdef STELLAE_BUNDLE
  ReadEnvStr $BundleTraceFile "GITHUB_ACTIONS"
  ${If} $BundleTraceFile == "true"
    ReadEnvStr $BundleTraceFile "STELLAE_BUNDLE_TEST_TRACE"
  ${Else}
    StrCpy $BundleTraceFile ""
  ${EndIf}
  !insertmacro BundleTrace "init"
!endif
  SetRegView 32
!ifdef STELLAE_FONT_DLC
  ; Capture existing profile state before Setup can create or replace it.
  StrCpy $FreshFontProfile "1"
  ReadRegDWORD $ResumeInitialFont HKCU "${STELLAE_REG_KEY}" "InitialFontPending"
  ClearErrors
  ReadRegDWORD $R9 HKCU "${STELLAE_REG_KEY}" "Hant"
  ${IfNot} ${Errors}
    StrCpy $FreshFontProfile "0"
  ${EndIf}
  ReadRegStr $R9 HKCU "${STELLAE_REG_KEY}" "RimeUserDir"
  ${If} $R9 != ""
    StrCpy $FreshFontProfile "0"
  ${EndIf}
!endif
  ${If} ${IsNativeARM64}
    Abort "This build supports x64 and x86 Windows."
  ${EndIf}
  ; if not version >= 8.1, quit and MessageBox(if not silent)
  ${IfNot} ${AtLeastWin8.1}
    IfSilent toquit
    MessageBox MB_OK '$(SYSTEMVERSIONNOTOK)'
toquit:
    Quit
  ${EndIf}

  ReadRegStr $R0 HKLM "${STELLAE_REG_KEY}" "InstallDir"
!ifdef STELLAE_FONT_DLC
  ${If} $R0 != ""
    StrCpy $FreshFontProfile "0"
  ${EndIf}
!endif
  StrCmp $R0 "" choose_directory
  StrCpy $INSTDIR $R0
  Goto skip
choose_directory:
  ; The default installation directory
!ifdef STELLAE_X64_BACKEND
  StrCpy $INSTDIR "$PROGRAMFILES64\${STELLAE_PROGRAM_DIRECTORY}"
!else
  ; Retained for explicitly selected historical dual-runtime packages.
  ; install x64 build for NativeARM64_WINDOWS11 and NativeAMD64_WINDOWS11
  ${If} ${AtLeastWin11} ; Windows 11 and above
    ${If} ${IsNativeARM64}
      StrCpy $INSTDIR "$PROGRAMFILES64\${STELLAE_PROGRAM_DIRECTORY}"
    ${ElseIf} ${IsNativeAMD64}
      StrCpy $INSTDIR "$PROGRAMFILES64\${STELLAE_PROGRAM_DIRECTORY}"
    ${Else}
      StrCpy $INSTDIR "$PROGRAMFILES\${STELLAE_PROGRAM_DIRECTORY}"
    ${Endif}
  ; install x64 build for NativeAMD64_BELLOW_WINDOWS11
  ${Else} ; Windows 10 or bellow
    ${If} ${IsNativeAMD64}
      StrCpy $INSTDIR "$PROGRAMFILES64\${STELLAE_PROGRAM_DIRECTORY}"
    ${Else}
      StrCpy $INSTDIR "$PROGRAMFILES\${STELLAE_PROGRAM_DIRECTORY}"
    ${Endif}
  ${Endif}
!endif
skip:
  ReadRegStr $R0 HKLM \
  "Software\Microsoft\Windows\CurrentVersion\Uninstall\${STELLAE_NAMESPACE}" \
  "UninstallString"
  StrCmp $R0 "" init_complete
!ifdef STELLAE_FONT_DLC
  StrCpy $FreshFontProfile "0"
!endif

  IfSilent upgrade_accepted 0
  MessageBox MB_OKCANCEL|MB_ICONINFORMATION "$(CONFIRMATION)" IDOK upgrade_accepted
  Abort

upgrade_accepted:
  ReadRegStr $PreviousInstallRoot HKLM ${STELLAE_REG_KEY} "WeaselRoot"
init_complete:
!ifdef STELLAE_FONT_DLC
  ${If} $ResumeInitialFont == "1"
    StrCpy $FreshFontProfile "1"
  ${EndIf}
!endif
  !insertmacro BundleTrace "init-ready"
FunctionEnd

Function PrepareInstallation
  StrCpy $LearningEngineDirectory $INSTDIR
  StrCmp $PreviousInstallRoot "" prepare_files
  IfFileExists "$PreviousInstallRoot\${STELLAE_SETUP_EXE}" 0 prepare_files
  IfFileExists "$PreviousInstallRoot\WeaselServer.exe" 0 previous_directory_valid
  Abort "The registered directory also contains Weasel. Its files have been preserved."
previous_directory_valid:
  StrCpy $LearningEngineDirectory $PreviousInstallRoot
prepare_files:
  InitPluginsDir
  SetOutPath "$PLUGINSDIR\profile-policy"
!ifdef STELLAE_FONT_DLC
  ; Preview the collection before the user decides whether to install it.
  ${If} ${AtLeastBuild} 14393
    SetOutPath "$PLUGINSDIR\font-payload"
    File "font-payload\NotoSansCJK-Regular.ttc"
    SetOutPath "$PLUGINSDIR\profile-policy"
  ${EndIf}
!endif
  ; Resolve all choices before removing an earlier installation.
  File "${STELLAE_SETUP_EXE}"
  ${GetParameters} $R0
  StrCpy $R2 ""
  IfSilent +2
  StrCpy $R2 "/interactive"
  ClearErrors
  ExecWait '"$PLUGINSDIR\profile-policy\${STELLAE_SETUP_EXE}" /choose $R2 $R0' $R4
  IfErrors preferences_failed
  IntCmp $R4 0 preferences_ready
  IntCmp $R4 1223 preferences_cancelled
preferences_failed:
  !insertmacro BundleTrace "preferences-failed exit=$R4"
  Abort "Use /s or /t, /group:fr-FR and /glyph:SC|TC|HK|JP|KR. Choose a Windows language with a distinct language ID."
preferences_cancelled:
  SetErrorLevel 1223
  Quit
preferences_ready:
!ifdef STELLAE_FONT_DLC
  ReadINIStr $InstallCjkFont "$PLUGINSDIR\profile-policy\input.ini" "Input" "InstallCjkFont"
  ReadINIStr $InstallLatinFont "$PLUGINSDIR\profile-policy\input.ini" "Input" "InstallLatinFont"
  ReadINIStr $InstallMathFont "$PLUGINSDIR\profile-policy\input.ini" "Input" "InstallMathFont"
  ; The optional page only stages IDs. Nothing is installed before confirmation.
!ifdef STELLAE_STANDARD
  StrCpy $OptionalFontZip "$INSTDIR\offline\fonts.zip"
  StrCpy $R2 "/choose-extras"
!else
  StrCpy $OptionalFontZip "$EXEDIR\stellae-dlc-fonts-${BUNDLE_VERSION}.zip"
  IfFileExists "$OptionalFontZip" 0 extras_ready
  StrCpy $R2 "/choose-fonts"
!endif
  IfSilent extras_ready
  File "StellaeSettings.exe"
  ClearErrors
  ExecWait '"$PLUGINSDIR\profile-policy\StellaeSettings.exe" $R2' $R4
  IfErrors extras_failed
  IntCmp $R4 0 extras_ready
  IntCmp $R4 1223 preferences_cancelled
extras_failed:
  Abort "Could not open the optional components page."
extras_ready:
!endif
  File "InstallProfilePolicy.ps1"
  File "NativeProfileSnapshot.ps1"
  File "AppearanceConfig.ps1"
  File "LearningStore.ps1"
  File "LearningStoreNative.cs"
  File "LearningStore.lua"
  File "DlcNamespace.ps1"
!ifdef STELLAE_BUNDLE
  File /oname=appearance-shared-manifest.json "shared-payload\shared-manifest.json"
  File /oname=source-layout.json "shared-payload\migrations\source-layout.json"
!endif
  StrCpy $ProfilePolicyPowerShell "$SYSDIR\WindowsPowerShell\v1.0\powershell.exe"
  ${If} ${RunningX64}
    StrCpy $ProfilePolicyPowerShell "$WINDIR\Sysnative\WindowsPowerShell\v1.0\powershell.exe"
  ${EndIf}
  ClearErrors
  ExecWait '"$ProfilePolicyPowerShell" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$PLUGINSDIR\profile-policy\InstallProfilePolicy.ps1" -Action Capture -StateFile "$PLUGINSDIR\profile-policy\input-before.json"' $R4
  IfErrors profile_capture_failed
  IntCmp $R4 0 profile_capture_ready
profile_capture_failed:
  !insertmacro BundleTrace "profile-capture-failed exit=$R4"
  Abort "Could not read the current Windows input settings. No installation changes were made."
profile_capture_ready:
  !insertmacro BundleTrace "profile-capture-ready"
  ClearErrors
  ExecWait '"$ProfilePolicyPowerShell" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$PLUGINSDIR\profile-policy\LearningStore.ps1" -Action Preflight -EngineDirectory "$LearningEngineDirectory" -WorkDirectory "$PLUGINSDIR\learning-upgrade" -ReportFile "$PLUGINSDIR\profile-policy\learning-preflight.json"' $R4
  IfErrors learning_preflight_failed
  IntCmp $R4 0 learning_preflight_ready
learning_preflight_failed:
  !insertmacro BundleTrace "learning-preflight-failed exit=$R4"
  Abort "The old and new learning stores need a manual merge. Their original files, the installed program and service were preserved."
learning_preflight_ready:
  IfFileExists "$PLUGINSDIR\learning-upgrade\required.flag" 0 dlc_preflight_start
  StrCpy $LearningNeedsMigration "1"
dlc_preflight_start:
  ClearErrors
  ExecWait '"$ProfilePolicyPowerShell" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$PLUGINSDIR\profile-policy\DlcNamespace.ps1" -Action Preflight -StateFile "$PLUGINSDIR\dlc-upgrade-state.json" -RequiredFlag "$PLUGINSDIR\dlc-upgrade-required.flag"' $R4
  IfErrors dlc_preflight_failed
  IntCmp $R4 0 dlc_preflight_ready
dlc_preflight_failed:
  !insertmacro BundleTrace "dlc-preflight-failed exit=$R4"
  Abort "The old and new DLC modules need a manual merge. Their contents, the installed program and service were preserved."
dlc_preflight_ready:
  IfFileExists "$PLUGINSDIR\dlc-upgrade-required.flag" 0 user_upgrade_guard_check
  StrCpy $DlcNeedsMigration "1"
user_upgrade_guard_check:
  ${If} $LearningNeedsMigration == "0"
  ${AndIf} $DlcNeedsMigration == "0"
    Goto learning_guard_ready
  ${EndIf}
  ; Retain the frontend's existing singleton while its old process exits, so
  ; an application or autorun cannot reopen a store during the offline copy.
  System::Call 'advapi32::GetUserNameW(w .r6, *i ${NSIS_MAX_STRLEN}) i.r7'
  StrCmp $7 "0" learning_guard_failed
  System::Call 'kernel32::CreateMutexW(p 0, i 0, w "RimeStellaeServer-$6") p .s'
  Pop $LearningMutexHandle
  StrCmp $LearningMutexHandle "0" learning_guard_failed learning_guard_ready
learning_guard_failed:
  Abort "The learning upgrade could not reserve the frontend service. No installed files were changed."
learning_guard_ready:
  ; Reject appearance conflicts before stopping the service or replacing files.
  ClearErrors
!ifdef STELLAE_BUNDLE
  ExecWait '"$ProfilePolicyPowerShell" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$PLUGINSDIR\profile-policy\AppearanceConfig.ps1" -Action Preflight -SharedDirectory "$LearningEngineDirectory\data" -SharedManifest "$PLUGINSDIR\profile-policy\appearance-shared-manifest.json" -SourceLayout "$PLUGINSDIR\profile-policy\source-layout.json" -ReportFile "$PLUGINSDIR\profile-policy\appearance-preflight.json"' $R4
!else
  ExecWait '"$ProfilePolicyPowerShell" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$PLUGINSDIR\profile-policy\AppearanceConfig.ps1" -Action Preflight -SharedDirectory "$LearningEngineDirectory\data" -ReportFile "$PLUGINSDIR\profile-policy\appearance-preflight.json"' $R4
!endif
  IfErrors appearance_preflight_failed
  IntCmp $R4 0 appearance_preflight_ready
appearance_preflight_failed:
  !insertmacro BundleTrace "appearance-preflight-failed exit=$R4"
  Abort "Appearance settings need a manual merge. Resolve weasel.custom.yaml and stellae.custom.yaml or modified shared appearance files before upgrading. The installed program and service were preserved."
appearance_preflight_ready:
  !insertmacro BundleTrace "appearance-preflight-ready"
  ; Stage a byte-exact copy; the previous frontend keeps its original settings
  ; until the new appearance configuration has compiled successfully.
  ClearErrors
  ExecWait '"$ProfilePolicyPowerShell" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$PLUGINSDIR\profile-policy\AppearanceConfig.ps1" -Action Migrate -SharedDirectory "$LearningEngineDirectory\data" -PreflightReport "$PLUGINSDIR\profile-policy\appearance-preflight.json" -ReportFile "$PLUGINSDIR\profile-policy\appearance-staged.json"' $R4
  IfErrors appearance_migration_failed
  IntCmp $R4 0 appearance_migration_ready
appearance_migration_failed:
  !insertmacro BundleTrace "appearance-migration-failed exit=$R4"
  Abort "The appearance settings could not be prepared. Their original files and the installed program were preserved."
appearance_migration_ready:
  !insertmacro BundleTrace "appearance-migration-ready"
  StrCpy $R1 $PreviousInstallRoot
  StrCmp $R1 "" done
  IfFileExists "$R1\${STELLAE_SETUP_EXE}" 0 done
  !insertmacro BundleTrace "old-installation-removal"
!ifdef STELLAE_BUNDLE
  ; Retain the previous package's ownership before replacing root metadata.
  IfFileExists "$R1\package-manifest.json" 0 +2
  CopyFiles /SILENT "$R1\package-manifest.json" "$PLUGINSDIR\previous-package-manifest.json"
!endif
!ifndef STELLAE_BUNDLE
  IfFileExists $R1\data\*.* 0 call_uninstaller
  CreateDirectory $TEMP\${STELLAE_BINARY_BASE}-backup
  CopyFiles $R1\data\*.* $TEMP\${STELLAE_BINARY_BASE}-backup
!endif

call_uninstaller:
  ExecWait '"$R1\${STELLAE_SERVER_EXE}" /quit'
  StrCpy $LearningEngineDirectory $R1
  Call PrepareUserDataUpgrade
  ExecWait '"$R1\${STELLAE_SETUP_EXE}" /u'
  ; Remove registry keys
  DeleteRegKey HKLM "${STELLAE_REG_KEY}"
  DeleteRegKey HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\${STELLAE_NAMESPACE}"
  ; don't redirect on 64 bit system for auto run setting
  ${If} ${IsNativeARM64}
    SetRegView 64
  ${ElseIf} ${IsNativeAMD64}
    SetRegView 64
  ${Endif}
  DeleteRegValue HKLM "Software\Microsoft\Windows\CurrentVersion\Run" "${STELLAE_SERVER_TARGET}"
  ; recover back to 32bit view
  SetRegView 32
  ; Remove files and uninstaller
!ifndef STELLAE_BUNDLE
  Delete  "$R1\data\opencc\*.*"
  Delete  "$R1\data\preview\*.*"
  Delete  "$R1\data\*.*"
!endif
  RMDir /r "$R1\licenses"
  Delete "$R1\font-notices\OFL.txt"
  Delete "$R1\font-notices\NOTICE.txt"
  Delete "$R1\font-notices\font-manifest.json"
  RMDir "$R1\font-notices"
  Delete "$R1\script-fonts\lmroman10-regular.otf"
  Delete "$R1\script-fonts\latinmodern-math.otf"
  Delete "$R1\script-fonts\GUST-FONT-LICENSE.txt"
  Delete "$R1\script-fonts\NotoSans-OFL.txt"
  Delete "$R1\script-fonts\NOTICE.txt"
  RMDir "$R1\script-fonts"
  Delete "$R1\font-library\NotoSansCJK-Regular.ttc"
  Delete "$R1\font-library\lmroman10-regular.otf"
  Delete "$R1\font-library\NotoSans-VariableFont_wdth,wght.ttf"
  Delete "$R1\font-library\latinmodern-math.otf"
  RMDir "$R1\font-library"
  Delete "$R1\offline\fonts.zip"
  Delete "$R1\offline\math.zip"
  Delete "$R1\offline\physics.zip"
  Delete "$R1\offline\computer.zip"
  Delete "$R1\offline\poetry_mini.zip"
  Delete "$R1\offline\poetry_standard.zip"
  RMDir "$R1\offline"
  Delete  "$R1\*.*"
  RMDir   "$R1\data\opencc"
  RMDir   "$R1\data\preview"
  RMDir   "$R1\data"
  RMDir   "$R1"
  SetShellVarContext all
  Delete "$SMPROGRAMS\${STELLAE_PRODUCT_NAME}\Candidate Font.lnk"
  Delete "$SMPROGRAMS\${STELLAE_DISPLAY_ZH}輸入法\候選窗字體.lnk"
  Delete "$SMPROGRAMS\${STELLAE_DISPLAY_ZH}输入法\候选窗字体.lnk"
  Delete  "$SMPROGRAMS\$(DISPLAYNAME)\*.*"
  RMDir  "$SMPROGRAMS\$(DISPLAYNAME)"
  ; Prompt reboot
  SetRebootFlag true
  Sleep 800

done:
FunctionEnd

; Registry key to check for directory (so if you install again, it will
; overwrite the old one automatically)
InstallDirRegKey HKLM "${STELLAE_REG_KEY}" "InstallDir"

; The stuff to install
Section "${STELLAE_PRODUCT_NAME}"
  SetRegView 32

  SectionIn RO

  ; A distinct product must never overwrite an official Weasel directory.
  IfFileExists "$INSTDIR\WeaselServer.exe" 0 own_directory
  Abort "This directory belongs to Weasel. Select a separate directory."
own_directory:
  Call PrepareInstallation
  !insertmacro BundleTrace "program-copy-start"
  ; Write the new installation path into the registry
  ; redirect on 64 bit system
  ; HKLM ${STELLAE_REG_KEY} "InstallDir" "$INSTDIR"
  WriteRegStr HKLM ${STELLAE_REG_KEY} "InstallDir" "$INSTDIR"

  ; Reset INSTDIR for the new version
  StrCpy $INSTDIR "${WEASEL_ROOT}"

  IfFileExists "$INSTDIR\${STELLAE_SERVER_EXE}" 0 +2
  ExecWait '"$INSTDIR\${STELLAE_SERVER_EXE}" /quit'

  SetOverwrite try
  ; Set output path to the installation directory.
  SetOutPath $INSTDIR

!ifndef STELLAE_BUNDLE
  IfFileExists $TEMP\${STELLAE_BINARY_BASE}-backup\*.* 0 program_files
  CreateDirectory $INSTDIR\data
  CopyFiles $TEMP\${STELLAE_BINARY_BASE}-backup\*.* $INSTDIR\data
  RMDir /r $TEMP\${STELLAE_BINARY_BASE}-backup
!endif

program_files:
  File "LICENSE.txt"
  File "README.txt"
!ifdef STELLAE_BUNDLE
  File "StellaeSettings.exe"
!endif
  File "LICENSE-DOCS"
  File "SOURCES.md"
  File "THIRD_PARTY_NOTICES.md"
  File "package-manifest.json"
  File "package-license-index.json"
  File "InstallProfilePolicy.ps1"
  File "NativeProfileSnapshot.ps1"
  File "AppearanceConfig.ps1"
  File "LearningStore.ps1"
  File "LearningStoreNative.cs"
  File "LearningStore.lua"
  File "DlcNamespace.ps1"
  SetOutPath "$INSTDIR\licenses"
  File /r "licenses\*"
  SetOutPath $INSTDIR
  File "7-zip-license.txt"
  File "7z.dll"
  File "7z.exe"
  File "COPYING-curl.txt"
  File "start_service.bat"
  File "stop_service.bat"
  File "${STELLAE_BINARY_BASE}.dll"
  ${If} ${RunningX64}
    File "${STELLAE_BINARY_BASE}x64.dll"
  ${EndIf}
!ifdef STELLAE_X64_BACKEND
  ; Both application client architectures connect to this single x64 service.
  File "${STELLAE_DEPLOYER_EXE}"
  File "${STELLAE_SERVER_EXE}"
  File "rime.dll"
!else
  ; Retained for explicitly selected historical dual-runtime packages.
  ; install x64 build for NativeARM64_WINDOWS11 and NativeAMD64_WINDOWS11
  ${If} ${AtLeastWin11} ; Windows 11 and above
    ${If} ${IsNativeARM64}
      File "${STELLAE_DEPLOYER_EXE}"
      File "${STELLAE_SERVER_EXE}"
      File "rime.dll"

    ${ElseIf} ${IsNativeAMD64}
      File "${STELLAE_DEPLOYER_EXE}"
      File "${STELLAE_SERVER_EXE}"
      File "rime.dll"

    ${Else}
      File "Win32\${STELLAE_DEPLOYER_EXE}"
      File "Win32\${STELLAE_SERVER_EXE}"
      File "Win32\rime.dll"

    ${Endif}
  ; install x64 build for NativeAMD64_BELLOW_WINDOWS11
  ${Else} ; Windows 10 or bellow
    ${If} ${IsNativeAMD64}
      File "${STELLAE_DEPLOYER_EXE}"
      File "${STELLAE_SERVER_EXE}"
      File "rime.dll"

    ${Else}
      File "Win32\${STELLAE_DEPLOYER_EXE}"
      File "Win32\${STELLAE_SERVER_EXE}"
      File "Win32\rime.dll"

    ${Endif}
  ${Endif}

!endif
  CopyFiles /SILENT "$PLUGINSDIR\profile-policy\${STELLAE_SETUP_EXE}" "$INSTDIR"
!ifndef STELLAE_BUNDLE
  ; shared data files
  SetOutPath $INSTDIR\data
  File "data\default.yaml"
  File "data\stellae.yaml"
  File "data\key_bindings.yaml"
  File "data\punctuation.yaml"
  File "data\symbols.yaml"
  ; opencc data files
  SetOutPath $INSTDIR\data\opencc
  File "data\opencc\*.json"
  File "data\opencc\*.ocd*"
  ; images
  SetOutPath $INSTDIR\data\preview
  File "data\preview\*.png"
!else
  SetOutPath "$PLUGINSDIR\scheme-notices"
  File /r "scheme-notices\*"
  SetOutPath "$INSTDIR"
  File "BundleData.ps1"
  File "bundle-inputs.json"
  File "bundle-provenance.json"
  File "server-overlay-verification.json"
  File "base-package-license-index.json"
  SetOutPath "$PLUGINSDIR\shared-payload"
  File /r "shared-payload\*"
!ifdef STELLAE_FONT_DLC
  SetOutPath "$INSTDIR"
  File "Install-CandidateFont.ps1"
  File "CandidateFontNative.cs"
  SetOutPath "$INSTDIR\font-notices"
  File /r "font-notices\*"
  SetOutPath "$INSTDIR\script-fonts"
  File "script-fonts\NOTICE.txt"
  File "script-fonts\GUST-FONT-LICENSE.txt"
  File "script-fonts\NotoSans-OFL.txt"
!ifdef STELLAE_STANDARD
  SetOutPath "$INSTDIR\offline"
  File /oname=fonts.zip "${STELLAE_STANDARD}\fonts.zip"
  File /oname=math.zip "${STELLAE_STANDARD}\math.zip"
  File /oname=physics.zip "${STELLAE_STANDARD}\physics.zip"
  File /oname=computer.zip "${STELLAE_STANDARD}\computer.zip"
  File /oname=poetry_mini.zip "${STELLAE_STANDARD}\poetry_mini.zip"
  File /oname=poetry_standard.zip "${STELLAE_STANDARD}\poetry_standard.zip"
!endif
  ${If} ${AtLeastBuild} 14393
  ${AndIf} $InstallCjkFont == "1"
  ${AndIf} $FreshFontProfile == "1"
    WriteRegDWORD HKCU "${STELLAE_REG_KEY}" "InitialFontPending" "1"
  ${EndIf}
!endif
!endif

  SetOutPath $INSTDIR

  ; A new program can prepare retained user stores when no older program was
  ; installed. The singleton remains reserved before any engine deployment.
  StrCpy $LearningEngineDirectory $INSTDIR
  Call PrepareUserDataUpgrade
  !insertmacro BundleTrace "program-copy-ready"
  ClearErrors
  ExecWait '"$INSTDIR\${STELLAE_SETUP_EXE}" /apply "$PLUGINSDIR\profile-policy\input.ini" "$PLUGINSDIR\profile-policy\input-before.json"' $R4
  IfErrors profile_setup_failed
  IntCmp $R4 0 profile_setup_ready
profile_setup_failed:
  !insertmacro BundleTrace "profile-setup-failed exit=$R4"
  Abort "Rime stellae registration could not be completed."
profile_setup_ready:
  !insertmacro BundleTrace "profile-setup-ready"
  !insertmacro BundleTrace "profile-placement-ready"

  ; Write the uninstall keys for Windows
  WriteRegStr HKLM "${REG_UNINST_KEY}" "DisplayName" "$(DISPLAYNAME)"
  WriteRegStr HKLM "${REG_UNINST_KEY}" "DisplayIcon" '"$INSTDIR\${STELLAE_SERVER_EXE}"'
!ifdef STELLAE_BUNDLE
  WriteRegStr HKLM "${REG_UNINST_KEY}" "DisplayVersion" "${BUNDLE_VERSION} (frontend ${WEASEL_VERSION}.${WEASEL_BUILD})"
!else
  WriteRegStr HKLM "${REG_UNINST_KEY}" "DisplayVersion" "${WEASEL_VERSION}.${WEASEL_BUILD}"
!endif
  WriteRegStr HKLM "${REG_UNINST_KEY}" "UninstallString" '"$INSTDIR\uninstall.exe"'
  WriteRegStr HKLM "${REG_UNINST_KEY}" "Publisher" "${STELLAE_PRODUCT_NAME} contributors"
  WriteRegStr HKLM "${REG_UNINST_KEY}" "URLInfoAbout" "https://github.com/unknownnumbers/rime-stellae"
  WriteRegStr HKLM "${REG_UNINST_KEY}" "HelpLink" "https://github.com/unknownnumbers/rime-stellae#installation"
  WriteRegDWORD HKLM "${REG_UNINST_KEY}" "NoModify" 1
  WriteRegDWORD HKLM "${REG_UNINST_KEY}" "NoRepair" 1
  WriteUninstaller "$INSTDIR\uninstall.exe"

!ifdef STELLAE_BUNDLE
  ClearErrors
  ExecWait '"$ProfilePolicyPowerShell" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$INSTDIR\BundleData.ps1" -Action InstallNotices -SharedDirectory "$INSTDIR\scheme-notices" -PayloadDirectory "$PLUGINSDIR\scheme-notices" -CurrentPackageManifest "$INSTDIR\package-manifest.json" -PreviousPackageManifest "$PLUGINSDIR\previous-package-manifest.json" -ReportFile "$INSTDIR\notices-status.json"' $R4
  IfErrors notices_install_failed
  IntCmp $R4 0 notices_install_ready
notices_install_failed:
  !insertmacro BundleTrace "notices-helper-failed exit=$R4"
  Abort "Scheme notice installation failed. Existing modified files were preserved."
notices_install_ready:
  !insertmacro BundleTrace "notices-helper-ready"
  ClearErrors
  ExecWait '"$ProfilePolicyPowerShell" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$INSTDIR\BundleData.ps1" -Action Install -SharedDirectory "$INSTDIR\data" -PayloadDirectory "$PLUGINSDIR\shared-payload" -DeferMathIndex -ReportFile "$INSTDIR\scheme-status.json"' $R4
  IfErrors bundle_install_failed
  IntCmp $R4 0 bundle_install_ready
bundle_install_failed:
  !insertmacro BundleTrace "shared-helper-failed exit=$R4"
  Abort "Bundled scheme installation failed. Existing user data was preserved."
bundle_install_ready:
  !insertmacro BundleTrace "shared-helper-ready"
!endif
!ifdef STELLAE_FONT_DLC
  ${If} ${AtLeastBuild} 14393
    StrCpy $R8 ""
    StrCpy $R4 "selection"
    ${If} $InstallCjkFont != "1"
      StrCpy $R8 "-SkipCjk"
    ${ElseIf} $FreshFontProfile == "1"
      ClearErrors
      ReadRegStr $R3 HKCU "${STELLAE_REG_KEY}" "GlyphRegion"
      IfErrors default_font_failed
      StrCpy $R8 "-InitialPreset $R3"
    ${EndIf}
    SetOutPath "$PLUGINSDIR\font-payload"
    File "font-payload\font-manifest.json"
    File "font-payload\OFL.txt"
    File "font-payload\NOTICE.txt"
    File "script-fonts\NotoSans-VariableFont_wdth,wght.ttf"
    File "script-fonts\latinmodern-math.otf"
    ; Keep sources for later reinstalls. Windows registration is opt-in.
    SetOutPath "$INSTDIR\font-library"
    CopyFiles /SILENT "$PLUGINSDIR\font-payload\NotoSansCJK-Regular.ttc" "$INSTDIR\font-library"
    CopyFiles /SILENT "$PLUGINSDIR\font-payload\NotoSans-VariableFont_wdth,wght.ttf" "$INSTDIR\font-library"
    CopyFiles /SILENT "$PLUGINSDIR\font-payload\latinmodern-math.otf" "$INSTDIR\font-library"
    ${If} $InstallLatinFont == "1"
      StrCpy $R8 "$R8 -InstallLatin"
    ${EndIf}
    ${If} $InstallMathFont == "1"
      StrCpy $R8 "$R8 -InstallMath"
    ${EndIf}
    SetOutPath "$INSTDIR"
    StrCmp $R8 "-SkipCjk" default_font_ready
    ReadRegStr $R7 HKCU "${STELLAE_REG_KEY}" "RimeUserDir"
    ${If} $R7 == ""
      SetShellVarContext current
      StrCpy $R7 "$APPDATA\${STELLAE_USER_DIRECTORY}"
    ${EndIf}
    nsExec::Exec '"$ProfilePolicyPowerShell" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$INSTDIR\Install-CandidateFont.ps1" -SourceDirectory "$PLUGINSDIR\font-payload" -UserDirectory "$R7" $R8'
    Pop $R4
    StrCmp $R4 "0" default_font_ready
default_font_failed:
    !insertmacro BundleTrace "default-font-failed exit=$R4"
    Abort "Windows could not install the selected fonts."
default_font_ready:
    DeleteRegValue HKCU "${STELLAE_REG_KEY}" "InitialFontPending"
    !insertmacro BundleTrace "default-font-ready selection=$R8"
  ${Else}
    ; Noto's static OpenType collection requires Windows 10 build 14393.
    DeleteRegValue HKCU "${STELLAE_REG_KEY}" "InitialFontPending"
    !insertmacro BundleTrace "default-font-skipped-unsupported-build"
  ${EndIf}
!endif
  ; Deploy the installed shared configuration without a selection dialog.
  ${If} $DlcNeedsMigration == "1"
    ClearErrors
    ExecWait '"$ProfilePolicyPowerShell" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$INSTDIR\DlcNamespace.ps1" -Action Apply -StateFile "$PLUGINSDIR\dlc-upgrade-state.json"' $R4
    ${If} ${Errors}
      Abort "The verified DLC could not be installed. Original modules and backups were preserved."
    ${EndIf}
    ${If} $R4 != 0
      Abort "The verified DLC could not be installed. Original modules and backups were preserved."
    ${EndIf}
  ${EndIf}
  ${If} $LearningNeedsMigration == "1"
    ClearErrors
    ExecWait '"$ProfilePolicyPowerShell" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$INSTDIR\LearningStore.ps1" -Action Apply -EngineDirectory "$INSTDIR" -WorkDirectory "$PLUGINSDIR\learning-upgrade" -ReportFile "$INSTDIR\learning-upgrade-applied.json"' $R4
    ${If} ${Errors}
      Abort "The verified learning copies could not be installed. Original stores and backups were preserved."
    ${EndIf}
    ${If} $R4 != 0
      Abort "The verified learning copies could not be installed. Original stores and backups were preserved."
    ${EndIf}
  ${EndIf}
  ClearErrors
!ifdef STELLAE_FONT_DLC
  IfFileExists "$PLUGINSDIR\profile-policy\extras.txt" 0 deploy_without_extras
  ExecWait '"$INSTDIR\StellaeSettings.exe" /apply-extras "$PLUGINSDIR\profile-policy\extras.txt" "$OptionalFontZip"' $R4
  Goto deployment_result
deploy_without_extras:
!endif
  ExecWait '"$INSTDIR\${STELLAE_DEPLOYER_EXE}" /deploy' $R4
deployment_result:
  IfErrors bundle_deploy_failed
  IntCmp $R4 0 bundle_deploy_ready
bundle_deploy_failed:
  !insertmacro BundleTrace "deploy-failed exit=$R4"
  Abort "Scheme deployment did not complete. Existing user data was preserved."
bundle_deploy_ready:
  !insertmacro BundleTrace "deploy-ready"
  StrCpy $UserDataDeployed "1"
  ClearErrors
  ExecWait '"$ProfilePolicyPowerShell" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$INSTDIR\AppearanceConfig.ps1" -Action Finalize -SharedDirectory "$INSTDIR\data" -PreflightReport "$PLUGINSDIR\profile-policy\appearance-preflight.json" -ReportFile "$INSTDIR\appearance-migration-status.json"' $R4
  IfErrors appearance_finalize_failed
  IntCmp $R4 0 appearance_finalize_ready
appearance_finalize_failed:
  !insertmacro BundleTrace "appearance-finalize-failed exit=$R4"
  Abort "The new appearance settings could not be verified. Previous settings and backups were preserved."
appearance_finalize_ready:
  !insertmacro BundleTrace "appearance-finalize-ready"
  ${If} $DlcNeedsMigration == "1"
    ClearErrors
    ExecWait '"$ProfilePolicyPowerShell" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$INSTDIR\DlcNamespace.ps1" -Action Finalize -StateFile "$PLUGINSDIR\dlc-upgrade-state.json"' $R4
    ${If} ${Errors}
      Abort "The previous DLC namespace could not be archived. Original and migrated modules were preserved."
    ${EndIf}
    ${If} $R4 != 0
      Abort "The previous DLC namespace could not be archived. Original and migrated modules were preserved."
    ${EndIf}
  ${EndIf}
!ifdef STELLAE_BUNDLE
  ; Add the existing prepared English index only after namespace verification
  ; has finished. No scheme copy or deployment is repeated here.
  ClearErrors
  ExecWait '"$ProfilePolicyPowerShell" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$INSTDIR\BundleData.ps1" -Action EnsureMathIndex -SharedDirectory "$INSTDIR\data" -PayloadDirectory "$PLUGINSDIR\shared-payload" -ReportFile "$INSTDIR\math-index-status.json"' $R4
  IfErrors math_index_failed
  IntCmp $R4 0 math_index_ready
math_index_failed:
  Abort "The prepared math index could not be installed. Original catalogs and existing indexes were preserved."
math_index_ready:
  !insertmacro BundleTrace "math-index-ready"
!endif
  ${If} $LearningNeedsMigration == "1"
    ClearErrors
    ExecWait '"$ProfilePolicyPowerShell" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$INSTDIR\LearningStore.ps1" -Action Finalize -EngineDirectory "$INSTDIR" -WorkDirectory "$PLUGINSDIR\learning-upgrade" -ReportFile "$INSTDIR\learning-upgrade-status.json"' $R4
    ${If} ${Errors}
      Abort "The old learning stores could not be archived. Both generations were preserved."
    ${EndIf}
    ${If} $R4 != 0
      Abort "The old learning stores could not be archived. Both generations were preserved."
    ${EndIf}
  ${EndIf}
  Call ReleaseLearningGuard

  ; don't redirect on 64 bit system for auto run setting
  ${If} ${IsNativeARM64}
    SetRegView 64
  ${ElseIf} ${IsNativeAMD64}
    SetRegView 64
  ${Endif}
  ; Write autorun key
  WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Run" "${STELLAE_SERVER_TARGET}" '"$INSTDIR\${STELLAE_SERVER_EXE}"'
  ; Start ${STELLAE_PRODUCT_NAME}Server
  Exec '"$INSTDIR\${STELLAE_SERVER_EXE}"'

  ; Retire obsolete updater preferences from older installations.
  SetRegView 32
  DeleteRegValue HKCU "${STELLAE_REG_KEY}" "UpdateChannel"
  DeleteRegValue HKCU "${STELLAE_REG_KEY}\Updates" "CheckForUpdates"
  DeleteRegKey /ifempty HKCU "${STELLAE_REG_KEY}\Updates"

!ifdef STELLAE_FONT_DLC
  WriteRegStr HKCU "${STELLAE_REG_KEY}" "InstallCjkFont" "$InstallCjkFont"
  WriteRegStr HKCU "${STELLAE_REG_KEY}" "InstallLatinFont" "$InstallLatinFont"
  WriteRegStr HKCU "${STELLAE_REG_KEY}" "InstallMathFont" "$InstallMathFont"
!endif

  ; Prompt reboot
  StrCmp $PreviousInstallRoot "" +2
  SetRebootFlag true
  !insertmacro BundleTrace "install-ready"

SectionEnd

; Optional section (can be disabled by the user)
Section "Start Menu Shortcuts"
  SetShellVarContext all
  CreateDirectory "$SMPROGRAMS\$(DISPLAYNAME)"
  CreateShortCut "$SMPROGRAMS\$(DISPLAYNAME)\$(LNKFORMANUAL).lnk" "$INSTDIR\README.txt"
!ifdef STELLAE_BUNDLE
  CreateShortCut "$SMPROGRAMS\$(DISPLAYNAME)\$(LNKFORSETTING).lnk" "$INSTDIR\StellaeSettings.exe"
  CreateShortCut "$SMPROGRAMS\$(DISPLAYNAME)\$(LNKFORDICT).lnk" "$INSTDIR\StellaeSettings.exe" "/dict"
!else
  CreateShortCut "$SMPROGRAMS\$(DISPLAYNAME)\$(LNKFORSETTING).lnk" "$INSTDIR\${STELLAE_DEPLOYER_EXE}" "" "$SYSDIR\shell32.dll" 21
  CreateShortCut "$SMPROGRAMS\$(DISPLAYNAME)\$(LNKFORDICT).lnk" "$INSTDIR\${STELLAE_DEPLOYER_EXE}" "/dict" "$SYSDIR\shell32.dll" 6
!endif
  CreateShortCut "$SMPROGRAMS\$(DISPLAYNAME)\$(LNKFORSYNC).lnk" "$INSTDIR\${STELLAE_DEPLOYER_EXE}" "/sync" "$SYSDIR\shell32.dll" 26
  CreateShortCut "$SMPROGRAMS\$(DISPLAYNAME)\$(LNKFORDEPLOY).lnk" "$INSTDIR\${STELLAE_DEPLOYER_EXE}" "/deploy" "$SYSDIR\shell32.dll" 144
  CreateShortCut "$SMPROGRAMS\$(DISPLAYNAME)\$(LNKFORSERVER).lnk" "$INSTDIR\${STELLAE_SERVER_EXE}" "" "$INSTDIR\${STELLAE_SERVER_EXE}" 0
  CreateShortCut "$SMPROGRAMS\$(DISPLAYNAME)\$(LNKFORUSERFOLDER).lnk" "$INSTDIR\${STELLAE_SERVER_EXE}" "/userdir" "$SYSDIR\shell32.dll" 126
  CreateShortCut "$SMPROGRAMS\$(DISPLAYNAME)\$(LNKFORAPPFOLDER).lnk" "$INSTDIR\${STELLAE_SERVER_EXE}" "/weaseldir" "$SYSDIR\shell32.dll" 19
  CreateShortCut "$SMPROGRAMS\$(DISPLAYNAME)\$(LNKFORUNINSTALL).lnk" "$INSTDIR\uninstall.exe" "" "$INSTDIR\uninstall.exe" 0

SectionEnd

;--------------------------------

; Uninstaller

Section "Uninstall"
  SetRegView 32
  IfFileExists "$INSTDIR\WeaselServer.exe" 0 uninstall_own_directory
  Abort "This directory also contains Weasel. Its files have been preserved."
uninstall_own_directory:

  ExecWait '"$INSTDIR\${STELLAE_SERVER_EXE}" /quit'

  ExecWait '"$INSTDIR\${STELLAE_SETUP_EXE}" /u'
  DeleteRegValue HKCU "${STELLAE_REG_KEY}" "InitialFontPending"

  DeleteRegValue HKCU "${STELLAE_REG_KEY}" "InstallCjkFont"
  DeleteRegValue HKCU "${STELLAE_REG_KEY}" "InstallRomanFont"
  DeleteRegValue HKCU "${STELLAE_REG_KEY}" "InstallLatinFont"
  DeleteRegValue HKCU "${STELLAE_REG_KEY}" "InstallMathFont"

  ; Remove registry keys
  DeleteRegKey HKLM "${STELLAE_REG_KEY}"
  DeleteRegKey HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\${STELLAE_NAMESPACE}"
  ; don't redirect on 64 bit system for auto run setting
  ${If} ${IsNativeARM64}
    SetRegView 64
  ${ElseIf} ${IsNativeAMD64}
    SetRegView 64
  ${Endif}
  DeleteRegValue HKLM "Software\Microsoft\Windows\CurrentVersion\Run" "${STELLAE_SERVER_TARGET}"

  ; Remove files and uninstaller
  SetOutPath $TEMP
!ifdef STELLAE_BUNDLE
  StrCpy $ProfilePolicyPowerShell "$SYSDIR\WindowsPowerShell\v1.0\powershell.exe"
  ${If} ${RunningX64}
    StrCpy $ProfilePolicyPowerShell "$WINDIR\Sysnative\WindowsPowerShell\v1.0\powershell.exe"
  ${EndIf}
  ExecWait '"$ProfilePolicyPowerShell" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$INSTDIR\BundleData.ps1" -Action Uninstall -SharedDirectory "$INSTDIR\data"' $R4
  IntCmp $R4 0 bundle_uninstall_ready
  Abort "Could not safely remove managed shared resources. The files were preserved."
bundle_uninstall_ready:
  ClearErrors
  ExecWait '"$ProfilePolicyPowerShell" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$INSTDIR\BundleData.ps1" -Action UninstallNotices -SharedDirectory "$INSTDIR\scheme-notices" -PreviousPackageManifest "$INSTDIR\package-manifest.json"' $R4
  IfErrors notices_uninstall_failed
  IntCmp $R4 0 notices_uninstall_ready
notices_uninstall_failed:
  Abort "Could not safely remove managed scheme notices. The files were preserved."
notices_uninstall_ready:
  RMDir "$INSTDIR\scheme-notices"
!else
  Delete  "$INSTDIR\data\opencc\*.*"
  Delete  "$INSTDIR\data\preview\*.*"
  Delete  "$INSTDIR\data\*.*"
!endif
  RMDir /r "$INSTDIR\licenses"
  Delete "$INSTDIR\font-notices\OFL.txt"
  Delete "$INSTDIR\font-notices\NOTICE.txt"
  Delete "$INSTDIR\font-notices\font-manifest.json"
  RMDir "$INSTDIR\font-notices"
  Delete "$INSTDIR\script-fonts\lmroman10-regular.otf"
  Delete "$INSTDIR\script-fonts\latinmodern-math.otf"
  Delete "$INSTDIR\script-fonts\GUST-FONT-LICENSE.txt"
  Delete "$INSTDIR\script-fonts\NotoSans-OFL.txt"
  Delete "$INSTDIR\script-fonts\NOTICE.txt"
  RMDir "$INSTDIR\script-fonts"
  Delete "$INSTDIR\font-library\NotoSansCJK-Regular.ttc"
  Delete "$INSTDIR\font-library\lmroman10-regular.otf"
  Delete "$INSTDIR\font-library\NotoSans-VariableFont_wdth,wght.ttf"
  Delete "$INSTDIR\font-library\latinmodern-math.otf"
  RMDir "$INSTDIR\font-library"
  Delete "$INSTDIR\offline\fonts.zip"
  Delete "$INSTDIR\offline\math.zip"
  Delete "$INSTDIR\offline\physics.zip"
  Delete "$INSTDIR\offline\computer.zip"
  Delete "$INSTDIR\offline\poetry_mini.zip"
  Delete "$INSTDIR\offline\poetry_standard.zip"
  RMDir "$INSTDIR\offline"
  Delete  "$INSTDIR\*.*"
  RMDir  "$INSTDIR\data\opencc"
  RMDir  "$INSTDIR\data\preview"
  RMDir  "$INSTDIR\data"
  RMDir  "$INSTDIR"
  SetShellVarContext all
  Delete  "$SMPROGRAMS\$(DISPLAYNAME)\*.*"
  RMDir  "$SMPROGRAMS\$(DISPLAYNAME)"

  ; Prompt reboot
  SetRebootFlag true

SectionEnd

Function OpenUserFolder
  Exec '"$INSTDIR\${STELLAE_SERVER_EXE}" /userdir'
FunctionEnd
