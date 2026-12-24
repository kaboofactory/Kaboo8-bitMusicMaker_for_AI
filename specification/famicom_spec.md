# 2A03

初版のプロファイルはNTSC。fcセットごとに内蔵APUを1基持つ。物理名はpulse1、pulse2、triangle、noise、dpcm。内蔵チャネルはAPU側でまとめてミックスする。

- pulseはdutyIndex 0～3、volume 0～15の固定音量。スイープは初版無効。
- triangleはゲート制御のみ。独立した音量やデューティ指定を拒否する。
- noiseはperiodIndex 0～15、shortMode真偽値、volume 0～15。
- dpcmはassetIdとrateIndex 0～15。初版はループなし。素材は符号化済みの生バイトに限定し、長さは16n+1バイト、nは0～255。範囲外を自動で切り詰めない。

タイマーの表現範囲外は発音位置付きのエラーにする。[APU資料](https://www.nesdev.org/wiki/APU_registers)を参照し、P0で採用コアのリセットと停止動作を確認する。
