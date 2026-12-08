# Brief: Cosmic Origins on BGAPI (cosmic-importer)

> Status: APPROVED 2026-11-28 (BaiGanio/baiganio-platform#4). Revised 2026-11-28 (BaiGanio/baiganio-platform#5, #6), 2026-12-08 (BaiGanio/baiganio-platform#7, #8, #9). Copied from baiganio-platform `plans/cosmic-origins/brief-cosmic-importer.md`. Do not edit it here.
> To change it, open an issue in `BaiGanio/baiganio-platform` (template "Change request").
> Master plan: baiganio-platform `plans/cosmic-origins/README.md` (private).
> This brief has all you need. You do not need the platform repo.

## Goal

Build the data for the Cosmic Origins website, and send it to BGAPI.
- It runs on one Mac, about once a year. It is not deployed.
- It is the only client that writes to the Cosmic catalog.
- The website (`BaiGanio/cosmic-origins`) only reads. It has no import code.
- **This repo is public.** Never commit a secret.

## What it does

1. Get facts from the free sources in `docs/data-sources.md`. That file is the source of
   truth for sources, filters, licenses and credit text. A source whose terms are not known
   is not used. To add a source, open a change request (see "Change requests" below).
2. Map each object to the object shape below.
3. Find **real photos** only. No concept art, ever.
   - Drop a NASA result when its title or keywords contain "artist", "illustration",
     "concept", "rendering" or "animation".
   - Keep a block list of image URLs that must never go in.
   - Use only hosts that BGAPI accepts (see "Contract").
   - Copy the credit text exactly as the image page gives it.
4. **No photo, no upload.** Keep a list of the objects with no photo left
   (slug, name, category, what was searched). The next import adds them when a photo is found.
5. A person checks the objects and images before they are sent.
6. Send batches of max 1000 to `POST /import`. Print `inserted / updated / rejected` and
   the length of the no-photo list.
7. After the import, read `GET /catalog`. Print the object count and its gzip size.
   Warn at 16,000 objects or 800 KB (80% of the scale trigger: 20k objects or 1 MB).
   Past the trigger, search moves to the server (master plan §11).

## Contract

**Keycloak** (client credentials, no person)

| Item | Dev | Real |
|---|---|---|
| Issuer | `http://localhost:8080/realms/baiganio-dev` | `https://auth.baiganio.io/realms/baiganio` |
| Client ID | `cosmic-importer` | `cosmic-importer` |
| Secret | `cosmic-importer-secret` (public, local only) | env `COSMIC_IMPORTER_SECRET`, shell only |

Token: `POST {issuer}/protocol/openid-connect/token` with `grant_type=client_credentials`.
The token has audience `bgapi-api` and the role `cosmic-import`.

**BGAPI** (base `/api/cosmic`; dev `https://localhost:44364`, real `https://api.baiganio.io`)

| Method and path | Who | Answer |
|---|---|---|
| `POST /import` | `cosmic-import` | `{ inserted, updated, rejected: [{ slug, reason }] }` |
| `DELETE /objects/{slug}` | `cosmic-import` | 204, or 404 for an unknown slug |
| `DELETE /objects?all=true` | `cosmic-import` | `{ deleted }`; 400 without `all=true` |
| `GET /catalog` | everyone | `{ version, count, items }` |
| `GET /objects/{slug}` | everyone | the object |

- `POST /import`: max 1000 objects per call. Upsert by `slug`. It never deletes.
  A bad object is rejected; the rest of the batch still goes in.
- To remove one object (a wrong pairing, a duplicate), use `DELETE /objects/{slug}`.
- To start clean, add a `send` option (for example `--fresh`): call `DELETE /objects?all=true`,
  then import the approved set. Never send a delete-all from any other path. Between the two
  calls the website shows an empty catalog; if the import fails, it stays empty until the next
  `send`.
- Errors are ProblemDetails. Stop on a 401 or 403. On a 429, wait for `Retry-After`.
  The import limit is 10 requests / minute per client.

**Object shape**

```json
{
  "slug": "messier-31", "name": "Andromeda Galaxy", "aliases": ["M 31", "NGC 224"],
  "category": "galaxy", "subcategory": "spiral", "constellation": "Andromeda",
  "ra": "00h 42m 44.3s", "dec": "+41° 16′ 09″", "distanceLy": 2537000, "magnitude": 3.44,
  "discovered": "964", "description": "", "tags": ["local-group"],
  "facts":   [{ "key": "diameter", "label": "Diameter", "value": "152000", "unit": "ly" }],
  "images":  [{ "url": "https://images-assets.nasa.gov/...", "thumbUrl": "https://images-assets.nasa.gov/...",
                "credit": "NASA/JPL-Caltech", "license": "public-domain", "sourcePage": "https://images.nasa.gov/details/...",
                "title": "The title of the image page.",
                "description": "The text of the image page.",
                "released": "2000-08-24",
                "aboutObject": { "names": ["Messier 31", "Andromeda Galaxy"], "types": ["Local Universe : Galaxy : Type : Spiral"],
                                 "distance": "2.5 million light years", "constellations": ["Andromeda"], "categories": ["Galaxies"] } }],
  "sources": [{ "catalog": "OpenNGC", "catalogId": "NGC0224", "license": "CC-BY-SA-4.0", "url": "https://github.com/mattiaverga/OpenNGC" }],
  "updatedAt": "2026-11-24T10:00:00Z"
}
```

- `slug`: lowercase `a-z 0-9 -`, max 80, unique. **Never changes**: browsers store it as a
  favorite. Make it from the main catalog ID (`messier-31`, `ngc-1976`, `kepler-22-b`).
- `category`: one of `galaxy, nebula, cluster, star, exoplanet, solar_system, exotic`.
- `name` required. At least one `sources` entry with a `license`.
- At least 1 image. Every image has `credit`, `license` and `sourcePage`.
- Image `url` / `thumbUrl`: `https` only, on one of these hosts: `images-assets.nasa.gov`,
  `cdn.esahubble.org`, `cdn.esawebb.org`, `cdn.eso.org`, `storage.noirlab.edu`.
- Image `description`: optional, plain text (no HTML), as the image page gives it. Max 4000 characters.
- Image `title`: optional, plain text (no HTML), as the image page gives it. Max 300 characters.
- Image `released`: optional, `yyyy-MM-dd`, the release date of the image page. An unsure date is left out.
- Image `aboutObject`: optional, the "About the Object" box of the image page, as the page writes it:
  `names`, `types`, `constellations`, `categories` (lists of plain-text strings, max 50 items, each max
  200 characters) and `distance` (plain text, max 200). Every field is optional. NASA pages have no box.
  It describes the image, not our object: never copy it into the object's facts.
- Units are in the field name (`distanceLy`). Values special to one catalog go in `facts`.
- `updatedAt` is set by BGAPI. It is ignored on import.

The machine-readable contract is `cosmic.schema.json` (copied next to this brief). The example and the rules above must match it. Each repo has a test that checks its code against it. Here: a test that every payload the importer builds passes the schema.

## Rules

- Config from command-line options or environment variables only. Never commit a secret.
- Be slow and polite to the sources: one request at a time, obey 429 and `Retry-After`,
  a generic User-Agent with no personal data. Cache answers on disk.
- Downloads are untrusted. Never run code from a download.
- Do not change BGAPI or this brief to fit the data. A misfit is a change request.

## Works when

1. The send to local BGAPI prints `rejected: 0`. A second run prints `inserted: 0`.
2. Every object sent has at least 1 image on an allowed host, with `credit`, `license`
   and `sourcePage`.
3. The run prints the object count and the gzip size of `/catalog`, and warns at 80%.
4. A 401 or 403 stops the run. A 429 makes it wait.
5. `git grep -i secret` finds no real secret. Only the public dev secret, and code that reads
   `COSMIC_IMPORTER_SECRET`.
6. `send --fresh` to local BGAPI prints `deleted: n`, then `rejected: 0`. After it, `/catalog`
   holds only the approved objects. A plain `send` never calls a delete.
7. Every image sent carries its `title`, and `released` and `aboutObject` when the page has them.
   Objects approved before 2026-11-28 are approved again first, so they carry these fields.

## Doc updates

- `README.md`: link this brief as the contract.
- `docs/data-sources.md` (copied from the platform) replaces `docs/SOURCES.md`.
  Delete `docs/SOURCES.md` and fix the links to it (`README.md`, `docs/APPROACH.md`).
- Add an `AGENTS.md` (or `CLAUDE.md`) with the "Platform contract" line below.

## Change requests

This brief and `docs/data-sources.md` are copies. Do not edit them here.
To change them, or when the code already differs from them, open a GitHub issue in
`BaiGanio/baiganio-platform` (template "Change request").

Platform contract line for the agent file:

> **Platform contract.** This repo is part of the BaiGanio platform. Its contract is
> `docs/briefs/cosmic-origins.md` and `docs/data-sources.md`. When a change would break
> them, or the code already differs from them, open a GitHub issue in
> `BaiGanio/baiganio-platform` (template "Change request"). Do not edit the copies.
