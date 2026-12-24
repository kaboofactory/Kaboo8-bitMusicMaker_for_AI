# ライセンスの適用範囲

- [MITライセンス](../LICENSE.md)の対象は、本プロジェクト独自のC#コード、テスト、スクリプト、JSON Schema、仕様書、AI向けガイドなど。第三者のコード、素材、ライセンス文書は対象外。
- 音源ブリッジ `src/native/bridge.cpp` は [LGPL 2.1以降](native/Nes_Snd_Emu.txt) の対象。配布版では `license/source/bridge.cpp` に同じコードを収録する。
- 改修版を配布するときは、MITの著作権表示・許諾文のほか、同梱する各ライブラリの表示やライセンスを維持し、LGPL対象部分については配布版に対応するソースと再ビルド手順を提供し、ライブラリの差し替えを可能にする。

## 同梱ソフトウェアと素材

このフォルダにライセンス本文と出典をまとめている。外部ライブラリの原本に含まれる権利表記も維持する。

| 場所 | 内容 |
|---|---|
| [native/Nes_Snd_Emu.txt](native/Nes_Snd_Emu.txt)・[native/ymfm.txt](native/ymfm.txt) | 音源エンジン |
| [drums/CC0.txt](drums/CC0.txt)・[drums/SOURCES.txt](drums/SOURCES.txt) | 標準ドラムの利用条件と出典 |
| [lame/COPYING](lame/COPYING)・[lame/LICENSE](lame/LICENSE) | MP3エンコーダー。上流のソースアーカイブも同じ場所に保管 |
| [audio/NAudio.Lame.txt](audio/NAudio.Lame.txt)・[audio/NAudio.Core-NLayer.txt](audio/NAudio.Core-NLayer.txt) | 音声処理ライブラリ |
| [dotnet/LICENSE.TXT](dotnet/LICENSE.TXT)・[dotnet/THIRD-PARTY-NOTICES.TXT](dotnet/THIRD-PARTY-NOTICES.TXT) | .NETランタイムと第三者表記 |

- [Nes_Snd_Emu](https://github.com/jamesathey/Nes_Snd_Emu) dc09f123f9d5083b40c6710aa991a96b4e711e6c、Shay Greenほか。使用コアはLGPL 2.1以降。Kaboo.Chips.dllの橋渡しコードもLGPL 2.1以降で提供する。
- [ymfm](https://github.com/aaronsgiles/ymfm) 7c14828549bcfc0fde5347aa32518eb25386d68b、Aaron Giles、BSD 3-Clause。
- MP3変換は[LAME](https://lame.sourceforge.io/) 3.100（LGPL、[プロジェクトサイト](https://www.mp3dev.org/)）を独立DLLとして使用。NAudio.Lame 2.1.0同梱版。[上流ソースのミラー](https://deb.debian.org/debian/pool/main/l/lame/lame_3.100.orig.tar.gz)を収録。
- NAudio.Core 2.1.0、NAudio.Lame 2.1.0、NLayer 1.16.0 はMIT。Microsoft .NET 10ランタイムの権利表記はdotnet/LICENSE.TXTとdotnet/THIRD-PARTY-NOTICES.TXTに収録。
- [Virtuosity Drums](https://versilian-studios.com/virtuosity-drums/) 6音、CC0 1.0。drums/SOURCES.txtに元ファイル名と変換条件を記載。FFmpegは開発時の変換・試験だけに使用。

LGPLライブラリは差し替え、改変、改変のデバッグに必要な解析が可能。音源DLLはVS 2026 CommunityのC++ x64環境で開発時はsrc/native/build.cmd、配布版はlicense/source/build.cmdを実行し、生成されたKaboo.Chips.dllで置換する。LAMEの再ビルド手順は同梱アーカイブ内のINSTALL等を参照。各ライブラリは各ライセンス記載の無保証条件で提供される。
