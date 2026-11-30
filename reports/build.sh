#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")"

if [ -d "$HOME/.TinyTeX/bin/x86_64-linux" ]; then
    export PATH="$HOME/.TinyTeX/bin/x86_64-linux:$PATH"
fi

for cmd in pdflatex biber; do
    if ! command -v "$cmd" >/dev/null 2>&1; then
        echo "Error: '$cmd' not found in PATH (checked \$HOME/.TinyTeX/bin/x86_64-linux)." >&2
        exit 1
    fi
done

echo "[1/4] pdflatex pass 1..."
pdflatex -interaction=nonstopmode -halt-on-error main.tex >/dev/null

echo "[2/4] biber..."
biber main >/dev/null

echo "[3/4] pdflatex pass 2..."
pdflatex -interaction=nonstopmode -halt-on-error main.tex >/dev/null

echo "[4/4] pdflatex pass 3..."
pdflatex -interaction=nonstopmode -halt-on-error main.tex >/dev/null

if [[ "${1:-}" != "--keep-aux" ]]; then
    rm -f main.aux main.bbl main.bcf main.blg main.lof main.log main.lot main.out main.run.xml main.toc
fi

echo "Done: $(pwd)/main.pdf ($(du -h main.pdf | cut -f1))"
