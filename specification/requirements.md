# 要件定義と仕様索引

対象はWindows x64上で、既存の編集可能なプロジェクトを受け取り、試聴、修正、復元、再出力するローカルCLI。操作にネット接続、AIのAPIキー、DAWは不要。実装前の設計値はP0の測定結果に応じて更新する。

| ID | 利用者が確認できる結果 | 詳細 |
|---|---|---|
| R1 | ZIP展開後に依存関係を診断できる | [構成](architecture.md)、[出力](export_spec.md) |
| R2 | JSONと素材を別PCに移して同じ設定で出力できる | [データ](project_format.md)、[音色](instrument_spec.md) |
| R3 | 2A03＋VRC6、YM2608を各1～4組使える | [エンジン](audio_engine.md)、[2A03](famicom_spec.md)、[VRC6](vrc6_spec.md)、[YM2608](ym2608_spec.md) |
| R4 | 秒指定で局所修正し、拍の追加と減速を行える | [時間](timeline_spec.md)、[編集](editing_spec.md)、[効果](effect_spec.md) |
| R5 | AIから差分と試聴版を受け取り、元に戻せる | [CLI](cli_spec.md)、[試験](test_spec.md)、[TODO](development_todo.md) |

最短の受け入れ経路は、既存データの検証 → MP3試聴 → 1:20～1:25の音量変更 → 同区間の比較 → 復元。五線譜、GUI、音声からの採譜、生成AIの組み込みは初版対象外。新規データを外部から受け取れるかは独立して評価する。
