#!/bin/sh
# Kullanım kılavuzunu tek bir Word belgesine dönüştürür.
#   sh kullanim_kilavuzu/araclar/docx.sh <çıktı.docx>
# pandoc kuruluysa onu, değilse Docker'daki pandoc/core imajını kullanır.
set -eu

OUT="${1:?Kullanım: docx.sh <çıktı.docx>}"
DIR="$(cd "$(dirname "$0")/.." && pwd)"
PANDOC_IMAGE="pandoc/core:3.7"
mkdir -p "$(dirname "$OUT")"
OUT_ABS="$(cd "$(dirname "$OUT")" && pwd)/$(basename "$OUT")"

TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT

# Bölümleri sırayla birleştir: ön bilgi (---) ve "İçindekiler" geri bağlantısı çıkarılır.
for f in "$DIR"/[0-9][0-9]-*.md "$DIR"/sozluk.md; do
  awk 'NR==1 && /^---$/ { fm=1; next } fm && /^---$/ { fm=0; next } !fm' "$f" \
    | grep -v '^\[← İçindekiler\](README.md)$'
  printf '\n\n'
done > "$TMP/kilavuz.md"
cp "$DIR/araclar/baglantilar.lua" "$TMP/"

cat > "$TMP/meta.yaml" <<META
title: Siteteskop
subtitle: Kullanım Kılavuzu
date: "$(date +%d.%m.%Y)"
lang: tr-TR
toc-title: İçindekiler
META

ARGS="--from gfm --to docx --toc --toc-depth=2 --lua-filter=baglantilar.lua --metadata-file=meta.yaml -o kilavuz.docx kilavuz.md"

if command -v pandoc >/dev/null 2>&1; then
  (cd "$TMP" && pandoc $ARGS)
else
  docker run --rm -v "$TMP:/data" -w /data "$PANDOC_IMAGE" $ARGS
fi

cp "$TMP/kilavuz.docx" "$OUT_ABS"
echo "Oluşturuldu: $OUT_ABS"
