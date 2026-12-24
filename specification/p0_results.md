# P0検証記録

- Windows x64、SDK 11.0.101、net10.0、VS 18のvcvars64、静的CRTでsrc/native/build.cmd成功。dotnet publish src/Kaboo.Cli -o output/tests/build-check 成功。
- Nes_Snd_Emu dc09f123f9d5083b40c6710aa991a96b4e711e6c（LGPL 2.1）、ymfm 7c14828549bcfc0fde5347aa32518eb25386d68b（BSD 3-Clause）。配布時にライセンス、コアとブリッジの対応ソース、再ビルド手順を含める。
- 2A03 1789773 Hz、VRC6 0x9000〜0xB002。OPNA 7987200 Hz、内部÷48、出力は位相累積で3または4サンプルを平均。ABI 1。doctorは各3基を初期化し、1基への書込み後に残り2基の出力を比較。実音を伴う独立性は別途試験する。
- Media Foundationに代えてNAudio.Lame 2.1.0と同梱libmp3lameを採用。NLayer 1.16.0で復号。1秒無音のMP3は25344バイト、復号1.032秒。差32msは全長差であり先頭遅延は未測定。
- ユーザ提供の実音素材、実機との比較録音は現時点でなし。T16の基準比較は未実施。
