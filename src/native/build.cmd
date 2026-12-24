@echo off
setlocal
pushd "%~dp0"
if not defined VSCMD_VER call "%ProgramFiles%\Microsoft Visual Studio\18\Community\VC\Auxiliary\Build\vcvars64.bat"
if errorlevel 1 exit /b 1
if not exist obj mkdir obj
pushd obj
set N=..\nes\nes_apu
set Y=..\ymfm\src
cl /nologo /EHsc /O2 /MT /DNDEBUG /std:c++17 /LD /I%N% /I%Y% ..\bridge.cpp %N%\Blip_Buffer.cpp %N%\Nes_Apu.cpp %N%\Nes_Oscs.cpp %N%\Nes_Vrc6_Apu.cpp %Y%\ymfm_adpcm.cpp %Y%\ymfm_opn.cpp %Y%\ymfm_ssg.cpp /Fe:..\Kaboo.Chips.dll
exit /b %errorlevel%
