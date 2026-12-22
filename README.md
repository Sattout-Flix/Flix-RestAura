# RestAura

Before a format it lists what is on the computer and backs it up; afterwards it restores what you tick.

## Build

    powershell -ExecutionPolicy Bypass -File build.ps1          # RestAura.exe (asks for admin)
    powershell -ExecutionPolicy Bypass -File build.ps1 -Test    # obj\RestAura-test.exe (no admin)

Only the compiler that ships with Windows is needed, so the code is C# 5.

## Layout

| Folder      | What is in it                                                        |
|-------------|----------------------------------------------------------------------|
| src\Core    | Item and manifest types, paths, running commands, the encrypted vault |
| src\Scan    | Finding programs, games, drivers, settings and icons                  |
| src\Work    | Backup, verify, restore and the safety checks                         |
| src\Ui      | The window (UI.xaml) and everything that draws it                     |
| src\Tests   | Self test and simulation                                              |

## Checks (run the test build)

    obj\RestAura-test.exe --selftest <folder>    # reads this computer, small backup and restore in a sandbox
    obj\RestAura-test.exe --simulate <folder>    # full backup and restore with every system command faked
    obj\RestAura-test.exe --shot <folder>        # pictures of the pages and dialogs

Each writes a report.txt or pictures into the folder. None of them restores anything onto the real system.