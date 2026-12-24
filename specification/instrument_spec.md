# 音色と素材

音色はプロジェクト内のinstrumentsに保持し、id、kind、paramsを必須とする。kindはpulse、triangle、noise、dpcm、vrcPulse、saw、fm、ssg、adpcm、rhythm。paramsは各音源仕様の列挙項目をすべて必須とし、追加項目は禁止。設定項目のない種類では空オブジェクトとする。音色はトラックから参照しチャネル名の末尾番号を除いた種類と一致させる。

素材はid、path、sha256で参照する。pathはassets/配下の相対パス。絶対パス、親参照、リンク経由の外部参照、大小文字だけ異なる衝突を拒否。保存・復元時に内容の一致を確認する。素材自体は付属を前提にしない。
