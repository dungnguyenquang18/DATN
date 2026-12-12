#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")"

if [ -d "$HOME/.TinyTeX/bin/x86_64-linux" ]; then
    export PATH="$HOME/.TinyTeX/bin/x86_64-linux:$PATH"
fi

if ! command -v xelatex >/dev/null 2>&1; then
    echo "Error: 'xelatex' not found in PATH (checked \$HOME/.TinyTeX/bin/x86_64-linux)." >&2
    exit 1
fi

echo "[1/2] xelatex pass 1..."
xelatex -interaction=nonstopmode -halt-on-error main.tex >/dev/null

echo "[2/2] xelatex pass 2..."
xelatex -interaction=nonstopmode -halt-on-error main.tex >/dev/null

if [[ "${1:-}" != "--keep-aux" ]]; then
    rm -f main.aux main.log main.nav main.out main.snm main.toc
fi

echo "Done: $(pwd)/main.pdf ($(du -h main.pdf | cut -f1))"
