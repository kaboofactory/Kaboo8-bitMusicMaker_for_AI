# VRC6

fcセットの追加チャネルはvrcPulse1、vrcPulse2、saw。vrcPulseはdutyIndex 0～7とvolume 0～15、sawはrate 0～63。内蔵矩形波の音色との取り違えは拒否する。周波数制御は標準モード固定。チップ共通の停止や分周変更は個別イベントから行わない。

[拡張音源資料](https://www.nesdev.org/wiki/VRC6_audio)と採用ライブラリの出力を照合し、連続発音、停止後の再開、APUとの音量比、別セットへの影響を確認する。
