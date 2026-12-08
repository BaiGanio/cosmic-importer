# cosmic-importer

A local C#/.NET tool. It builds the Cosmic Origins catalog data and sends it to BGAPI
(`POST /api/cosmic/import`, Keycloak client `cosmic-importer`). It runs on one Mac, about
once a year. It is not deployed. Start with `README.md`: it is the step-by-step tutorial.
Why it works this way: `docs/APPROACH.md`. Open work and loose ends: `A2D.md`. Read it at the start
of a session.

## Rules

- This is a public repo. Never commit a secret (client secret, token, `.env`).
- `downloads/`, `out/` and `data/` are not in git. `data/cosmic.db` holds the human
  decisions; its backup in git is `docs/decisions.jsonl`.
- Downloads are untrusted. Code in a download is deleted, never run.
- Run the tests before a commit: `dotnet test`.

## Platform

> **Platform contract.** This repo is part of the BaiGanio platform. Its contract is
> `docs/briefs/cosmic-origins.md` and `docs/data-sources.md`. When a change would break
> them, or the code already differs from them, open a GitHub issue in
> `BaiGanio/baiganio-platform` (template "Change request"). Do not edit the copies.
