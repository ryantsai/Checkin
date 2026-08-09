Unicode True
RequestExecutionLevel admin

!define PRODUCT_NAME "Attendance Card Reader"
!define SERVICE_NAME "AttendanceCardReader"
!define PUBLISH_DIR "..\artifacts\reader-worker\publish"

Name "${PRODUCT_NAME}"
OutFile "..\artifacts\Attendance.Reader.Setup.exe"
InstallDir "$PROGRAMFILES64\Attendance\CardReader"

Section "Install"
  SetOutPath "$INSTDIR"
  File /r "${PUBLISH_DIR}\*.*"

  nsExec::ExecToLog 'sc.exe stop "${SERVICE_NAME}"'
  nsExec::ExecToLog 'sc.exe delete "${SERVICE_NAME}"'
  nsExec::ExecToLog 'sc.exe create "${SERVICE_NAME}" binPath= "\"$INSTDIR\Attendance.Reader.Worker.exe\"" start= auto obj= LocalSystem DisplayName= "${PRODUCT_NAME}"'
  nsExec::ExecToLog 'sc.exe description "${SERVICE_NAME}" "Reads local cards, queues attendance events, and synchronizes them with the central server."'
  nsExec::ExecToLog 'sc.exe start "${SERVICE_NAME}"'

  WriteUninstaller "$INSTDIR\Uninstall.exe"
  WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\AttendanceCardReader" "DisplayName" "${PRODUCT_NAME}"
  WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\AttendanceCardReader" "UninstallString" '"$INSTDIR\Uninstall.exe"'
SectionEnd

Section "Uninstall"
  nsExec::ExecToLog 'sc.exe stop "${SERVICE_NAME}"'
  nsExec::ExecToLog 'sc.exe delete "${SERVICE_NAME}"'
  DeleteRegKey HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\AttendanceCardReader"
  RMDir /r "$INSTDIR"
SectionEnd
