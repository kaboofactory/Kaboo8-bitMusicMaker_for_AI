# AI作曲ガイド

## 最優先チェック　コード進行と実際の響き

新規作曲・音楽的な修正では、仕上げ前にまず[コード進行](composition/progressions.md)と各声部の実音を照合する。新規は全曲、部分修正は対象区間とその前後、ループ曲は末尾から先頭への接続も確認する。

特に強拍・長音・コードの切り替わりで、主旋律、ベース、伴奏、対旋律の間に意図しない濁りがないか、[和声チェック](composition/quality_check.md)の手順で確認する。

## 依頼別の参照先

依頼に直結する行から、必要な資料の該当見出しだけを読む。判断に迷ったときに関連資料を追加する。技法の一覧は選択肢であり、全項目を使う必要はない。

|依頼・疑問|参照先|
|---|---|
|ゲームの場面に合わせたい|[ゲーム音楽](composition/game_music.md)の場面別表。主題の再現は第3節、効果音は第6節|
|反復がおかしい、再生状態を切り替えたい|[継ぎ目](composition/game_music.md)の第5節、[出力・状態遷移](composition/game_playback.md)|
|旋律が不自然、覚えにくい|[旋律](composition/melody.md)、[奏法](composition/expression.md)|
|調や響きを変えたい|[音程・調性](composition/fundamentals.md)、[音階](composition/scales.md)、[和音](composition/chords.md)|
|着地や和声の流れを変えたい|[進行と終止](composition/progressions.md)、[借用・代理・転調](composition/modulation.md)|
|拍感や低音を直したい|[リズム](composition/rhythm.md)、[ベース](composition/bass.md)、[ドラム](composition/drums.md)|
|伴奏が忙しい、声部がぶつかる|[伴奏](composition/accompaniment.md)、[対旋律](composition/counterpoint.md)|
|展開や曲調を変えたい|[形式](composition/structure.md)、[編曲](composition/arrangement.md)、[ジャンル](composition/genres.md)|
|音が聞き取りにくい|[音色](composition/sound_design.md)、[ミックス](composition/mixing.md)|

## 作業の要点

- 新規では用途・尺・音源・主役を整理し、区間ごとに残す特徴と変化を決める。旋律と和声、低音と拍、各声部の音域を照合する。
- 修正では対象の時間・小節・声部と保持する要素を特定し、前後を含め旧版と比較する。
- 音量正規化: 書き出し後に WAV のピークとクリッピング数を確認し、音量が小さい場合は `edit gain` 等で全体を調整して、クリッピング `0` のままピーク **`-1.5〜-1.0 dBFS`（最大振幅の約 84〜89%）** 付近に整える（MP3 変換時の音割れを防ぐため `0 dBFS` ギリギリは避ける）。
- 音の強さと存在感: 主旋律が埋もれる・強すぎる場合は、`gainDb` や `velocity` だけでなく、音色の立ち上がり（FM の `ar` やキャリア `tl`、波形の鋭さ）と伴奏側（アルペジオ・和音等）の引き算をあわせて調整する。特に 2A03 矩形波や VRC6 鋸波など倍音の強い波形を FM 伴奏と混ぜる場合は、主旋律でも `gainDb: -6〜-8 dB` 程度まで抑えると伴奏と自然に馴染みやすい（逆に柔らかい FM リードは `ar: 20〜22`・キャリア `tl: 18〜20`・`gainDb: +1 dB` 程度を目安にする）。
- [品質評価](composition/quality_check.md)は対象項目だけ確認する。データ上の所見と試聴結果を分け、未確認の聴感を断定しない。
- [共通操作ガイド](../AI_GUIDE.md)に従い、音声・編集データ・簡潔な構成メモを渡す。

出典を確認するときは[参考資料](composition/references.md)を参照。
