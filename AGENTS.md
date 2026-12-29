# Repository Guidelines

## Project Structure

- `BE/` contains the .NET 8 solution. `ART.BE.App` hosts the ASP.NET API, admin UI, and SignalR hub. `ART.BE.JobRunner` runs background workers. Unit tests live in `ART.BE.Tests`, and `ART.Simulator` generates demo logs.
- `FE/src/` contains the Vue 3 dashboard. Find shared components in `components/base/`, API clients in `services/`, Pinia stores in `stores/`, and SCSS assets in `assets/styles/`.
- `logTransformer/` contains the PyTorch `logbert/` package, FastAPI entry point `fastapi_infer.py`, experiment configs, scripts, and pytest tests.
- `reports/` contains the LaTeX thesis, bibliography, figures, and slides. Edit chapter sources in `reports/chapters/`.

## Build and Run Locally

- From the root, run `dotnet build BE/ART.BE.sln` to compile the backend. From `BE/`, run `dotnet run --project ART.BE.App` and `dotnet run --project ART.BE.JobRunner` in separate terminals. Follow the [backend README](BE/README.md) to configure local services and check `/health`.
- From `FE/`, run `npm ci`, then `npm run dev` for the dashboard or `npm run build` to produce `dist/`. Set `VITE_BACKEND_URL` when using a different backend address.
- From `logTransformer/`, install dependencies with `python -m pip install -r requirements.txt` in a virtual environment. Use the [synthetic-data smoke test](logTransformer/README.md#quick-smoke-test-no-real-data-needed) to exercise training and prediction.
- Run `bash reports/build.sh` from the root to build the thesis PDF with pdfLaTeX and Biber.

## Coding Style

Use four-space indentation in C# and Python and two spaces in Vue files. Keep C# controllers thin and use `I<Name>Service` and `<Name>Dto` naming. Follow the [backend conventions](BE/docs/CONVENTIONS.md) when adding features. Use PascalCase Vue component filenames and snake_case Python modules and functions.

## Testing

Run `dotnet test BE/ART.BE.sln` for xUnit tests in `*Tests.cs`. Run `python -m pytest -v` from `logTransformer/` for `tests/test_*.py`. For dashboard changes, build the frontend and exercise the affected flow locally.

## Commits and Pull Requests

Use short, descriptive commit subjects. History includes `feat:`, `fix:`, `refactor:`, and `docs:`. Summarize the change and verification in each PR, link related issues when available, and include screenshots for visible dashboard changes. Use `BE/.env.example` and `FE/.env.example` as templates. Keep populated `.env` files local.
