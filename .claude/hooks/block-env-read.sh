#!/usr/bin/env bash
# PreToolUse kancası (Bash ve PowerShell): komutta .env dosyası geçiyorsa komutu engeller.
# .env.example serbesttir. Read/Edit araçları için kurallar .claude/settings.json içindedir.
payload=$(cat)
cmd=$(printf '%s' "$payload" | tr -d '\r\n' | sed -n 's/.*"command" *: *"\(\([^"\\]\|\\.\)*\)".*/\1/p')
rest=$(printf '%s' "$cmd" | sed 's/\.env\.example//g')
if printf '%s' "$rest" | grep -qE '\.env([^A-Za-z0-9_]|$)'; then
  printf '%s\n' '{"hookSpecificOutput":{"hookEventName":"PreToolUse","permissionDecision":"deny","permissionDecisionReason":"Proje kuralı: Claude .env dosyasını okuyamaz ve değiştiremez (.env.example serbest)."}}'
fi
exit 0
