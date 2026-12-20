#!/bin/sh
# Stop hook: kod modüllerinde commit edilmemiş değişiklik varken kullanım kılavuzu
# hiç değişmemişse Claude'a bir kez hatırlatır (AGENTS.md "User manual" kuralı).
input=$(cat)
# Hatırlatma zaten yapıldıysa (stop_hook_active) tekrar engelleme: sonsuz döngü olmasın.
echo "$input" | grep -q '"stop_hook_active"[[:space:]]*:[[:space:]]*true' && exit 0

cd "${CLAUDE_PROJECT_DIR:-.}" 2>/dev/null || exit 0
changes=$(git status --porcelain 2>/dev/null) || exit 0

code=$(printf '%s\n' "$changes" | grep -E '(frontend/src/modules/|backend/src/Modules/)' | grep -vE '\.test\.|/tests/')
manual=$(printf '%s\n' "$changes" | grep -E 'kullanim_kilavuzu/')

if [ -n "$code" ] && [ -z "$manual" ]; then
  printf '%s\n' '{"decision":"block","reason":"Modül kodunda commit edilmemiş değişiklik var ama kullanim_kilavuzu/ değişmemiş. Kullanıcıya görünen bir davranış değiştiyse kılavuzu güncelle (buton/alan adları ekrandakiyle aynı, kalın). Değişiklik kullanıcıya görünmüyorsa bunu kısaca belirtip bitir."}'
fi
exit 0
