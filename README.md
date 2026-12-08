# cosmic-importer

This tool builds the data for the Cosmic Origins website. Then it sends the data to BGAPI
(`POST /api/cosmic/import`, client `cosmic-importer`). It runs on one laptop, about once a year.

This README is a tutorial. Do the steps in order. Each step tells you what to run, what you get,
and how to look at it.

- Why we do it like this: [`docs/APPROACH.md`](docs/APPROACH.md)
- Sources and credits: [`docs/data-sources.md`](docs/data-sources.md) (a copy from the platform; do not edit it here)
- What is downloaded: [`docs/INVENTORY.md`](docs/INVENTORY.md)
- The contract: [`docs/briefs/cosmic-origins.md`](docs/briefs/cosmic-origins.md) (a copy from the platform). The decisions (D1-D60): BGAPI lab X01.
- Moved from `BGAPI/Tools/BGAPI.Cosmic.Importer/` on 2026-11-27
  ([BaiGanio/baiganio-platform#4](https://github.com/BaiGanio/baiganio-platform/issues/4)).

## The map

```text
downloads/ ──(1) facts──> out/messier.json ──(2) find images──> downloads/<image source>/
                                                    │
                                    (3) filter ─────┘──> out/image-candidates.json
                                                    │
                              (4) ask the model ────┤──> out/agent/<model>/ (one answer per image)
                                                    │
                                 (5) you check ─────┤──> data/cosmic.db (your choices)
                                    2 pages: code filter + model
                                                    │
                               (5c) you approve ────┤──> data/cosmic.db (the official set)
                                                    │
                                     (6) send ──────┘──> BGAPI
```

Every step reads files and writes files. Nothing is lost when you stop. You can run a step again.

## Step 0: get ready

You need:

| What | Why | Check |
| --- | --- | --- |
| .NET SDK 10 or newer | to build and run | `dotnet --version` |
| The `downloads/` folder (about 300 MB) | the source files | `ls downloads` |
| Ollama with `gemma4:26b` (16 GB) | only for step 4 | `ollama list` |
| `jq` (optional) | to look at the JSON | `jq --version` |

Run every command from the repo folder. The tool looks for `cosmic-importer.sln` to find its folders.

```sh
cd cosmic-importer
dotnet test --solution cosmic-importer.sln
```

All tests must pass.

**No `downloads/` folder?** It is not in git. There is no download command. Get each file by
hand from the URL in [`docs/INVENTORY.md`](docs/INVENTORY.md), and put it in the folder that the
table names. Check the SHA-256. The image files (step 2) come by themselves.

All commands have this form:

```sh
dotnet run --project src -- <command> [arguments]
```

Many commands take a list of objects: slugs with commas and no spaces, for example
`messier-31,messier-42`. With no list, they use the 6 sample objects: `messier-31`,
`messier-42`, `messier-13`, `messier-45`, `messier-102`, `messier-40`.

## Step 1: get the facts (offline)

```sh
dotnet run --project src
```

No command name. It reads only `downloads/` and asks the web nothing. It takes a few seconds.

You get:

| File | What is in it |
| --- | --- |
| `out/messier.json` | the 110 Messier objects, merged. Steps 2-6 read this file |
| `out/openngc.json`, `out/wikidata.json` | the same objects from one source only, to compare |
| `docs/report.md` | edge cases, empty fields, and where the sources do not agree |

Look at the data:

```sh
jq '.objects | length' out/messier.json
jq '.objects[] | select(.slug == "messier-42")' out/messier.json
open docs/report.md
```

Wrong value? Do not edit `out/`. Add an edge case to `docs/edge-cases.json` and run step 1 again.

## Step 2: find the images (uses the web, slow)

```sh
dotnet run --project src -- measure-search messier-31,messier-42
dotnet run --project src -- fetch-details  messier-31,messier-42
```

- `measure-search` searches 5 image sites (NASA, ESA/Hubble, ESA/Webb, ESO, NOIRLab).
  It writes `docs/search-measure.md` (how many hits each search form got).
- `fetch-details` gets the page of every hit. The page holds the credit and the license.

Both are polite: 1 request each second. They keep every answer in `downloads/<source>/`.
A second run asks the web nothing it already asked. So you can stop and start again.

Today only the 6 sample objects are on disk. The other 104 are not downloaded yet.

## Step 3: filter the images (offline)

```sh
dotnet run --project src -- build-candidates messier-31,messier-42
```

Use the same list as in step 2. It reads only the cache. Rules drop bad images (wrong host,
no license, no credit, ...). The rest get a score and a rank.

You get:

| File | What is in it |
| --- | --- |
| `out/image-candidates.json` | per object: `candidates` (kept) and `dropped` (with the reason) |
| `docs/images-report.md` | counts per object, drops by reason, every dropped image |
| `otherConstellation` on a candidate | the page puts the image in another constellation; the review drops it after the model (step 5) |

Look at the data:

```sh
jq -r '.objects[] | "\(.slug): \(.candidates | length) kept, \(.dropped | length) dropped"' out/image-candidates.json
open docs/images-report.md
```

To see the images, use the review page (step 5).

## Step 4: let the local model check the images (Ollama, slow)

The rules in step 3 can only read text. The model looks at the picture. It says "drop" for covers,
diagrams, labels, drawings, and more. Its rules are in [`docs/image-rules.md`](docs/image-rules.md).
You can edit them.

The model checks only the images that the code kept. Its answers change nothing by themselves.
You see them on the model page (step 5). A model drop counts only when you agree there.

### 4a. Start Ollama

```sh
ollama serve              # skip this if the Ollama app runs
ollama pull gemma4:26b    # one time only
curl -s localhost:11434/api/tags | jq -r '.models[].name'
```

The tool talks to `http://localhost:11434` only. Nothing goes to the cloud.

### 4b. Try it first on a few images (optional)

```sh
dotnet run --project src -- model-test
dotnet run --project src -- model-test messier-42 gemma4:26b,gemma4:e4b
dotnet run --project src -- model-test hard
```

- No arguments: `messier-42`, 5 kept and 5 dropped images, model `gemma4:26b`.
- A slug and a list of models: compare models on the same 10 images.
- `hard`: the hard cases of `messier-42` and `messier-45`.

It writes a table to `out/model-test.md` (or `out/model-test-hard.md`). The exact prompts go to
`out/model-prompts.md`. Answers are kept in `out/model/<model>/`, so a second run is fast.

### 4c. Run the agent on all images

```sh
dotnet run --project src -- agent
```

Other forms:

```sh
dotnet run --project src -- agent messier-102           # some objects only
dotnet run --project src -- agent "" gemma4:e4b         # all objects, other model
```

- Time: about 15-17 seconds for each image. The 6 sample objects have about 590 images:
  about 3 hours. It prints how much time is left.
- You can stop it with Ctrl+C. Each answer is kept in `out/agent/<model>/`. The next run
  starts where it stopped.
- When you change `docs/image-rules.md`, the prompt changes. Then it asks the model again.
- It writes `out/agent-results.json` every 10 images and at the end. This file holds only the
  objects of the **last** run. Images with no answer go to `out/agent-no-answer.txt`.

A quick look in the terminal (after the run says `Done`):

```sh
jq -r '.[] | "\(if .keep then "KEEP" else "DROP" end)  \(.score)  \(.sourceId)  \(.broken | join(","))  \(.reason)"' out/agent-results.json
```

Do **not** run step 3 again after this. It is not needed: the model page reads the answers itself.

## Step 5: check the images yourself (2 pages)

```sh
dotnet run --project src -- review               # model answers of gemma4:26b
dotnet run --project src -- review gemma4:e4b    # model answers of another model
```

It starts 2 pages. Stop them with Ctrl+C.

| Page | Address | Shows |
| --- | --- | --- |
| Code filter | http://localhost:5199/ | what the code rules kept and dropped (step 3) |
| Model | http://localhost:5199/model | what the model said about each image the code kept (step 4) |
| Marked | http://localhost:5199/marked | the other objects: images you marked, and images the constellation rule dropped, to look at later |

### 5a. The code filter page

- Tab **Kept**: the images that the rules and the model kept, best first. Untick an image to drop it.
- Tab **Dropped**: the images that a rule or the model dropped, and why. Tick an image to bring it back.
- **named only**: show only kept images whose title or page names the object.
- Click an image: you see it big, with the credit, the license, and a link to its page.
- **Save**: writes your choices to `data/cosmic.db`.

### 5b. The model page

- Tab **Model dropped**: the images the model wants to drop. Each card shows the broken rules,
  the model score and its reason, next to the code score.
- Tick **agree: drop it** on a card. Or click **Agree with all ... model drops** for one object.
- An agree saves at once to `data/cosmic.db`, as a normal drop. So the code filter page shows
  that image unticked too. Untick it to undo.
- No agree: the image stays kept, as the code decided.
- Tab **Model kept**: the images the model wants to keep. Look here for images the model missed.
- Badge **old rules**: you changed `docs/image-rules.md` (or the page text) after the model
  answered. Run the agent again.
- The page reads the answers when it loads. So you can run the agent and reload the page.

### 5b2. Mark an image as "other object"

Some images are real photos, but of another object. Example: "Seyfert's Sextet, NGC 6027",
found by the search "M40". Click **☆ mark: other object** on its card, on any page.

- It goes to `data/cosmic.db`, in full: title, names on the page, credit, links. No run changes it.
- The **Marked** page shows them all. **Unmark** takes one out.
- A mark does **not** change the final set. To drop the image from the object too, untick it or
  agree with the model drop.
- On the model page, a model drop with **only R9** (another object) shows **★ other object** already on.
  R9 together with another rule (for example R5, a spectrum) is junk, not another object: no mark.
  **Agree** drops it and marks it. **Undo** takes both out. Click the mark first to
  turn it off: then agree only drops it.

**The constellation rule (after the model).** An image that the code kept and the model kept, whose page
("About the Object") puts it in another constellation, is dropped: "constellation and object do not match".
- It shows in the Dropped tab of the code filter page, and with a red badge on the model page.
- It goes to the Marked page with the tag `constellation` and its reason.
- Not checked by the model yet, dropped by the model, or dropped by you: the rule does nothing.
- Tick it in the Dropped tab to bring it back. Then the rule leaves it alone.

**Page data kept for each image:** the release date (`released`, yyyy-MM-dd) and "About the Object"
(`about`: names, types, distance, constellations, categories). NASA has no "About the Object".

### 5b3. The texts (always saved)

- **Object description:** the Wikidata text (for example "Optical double star in the constellation
  Ursa Major."). You see it over each object. The website types it out on the detail page.
- **Image text:** the text of each image page (NASA, ESA/Hubble, ESA/Webb, ESO, NOIRLab).
  Click an image to read it.
- You do not pick them. **Approve** saves both. A mark saves the image text too.
- `send` sends both: the object description, and the image text as the image `description`
  (max 4000 characters; a longer text is cut).

### 5c. Approve an object: the official set

Each object has an **Approve** button, on both pages. It writes the final images of that object
to `data/cosmic.db`, in full: url, thumbnail, credit, license, page.

- The final images = what the code kept, minus your drops and your agreed model drops.
- On the code filter page, **Approve** saves your choices first.
- No run changes it. `build-candidates` and `agent` do not touch it. Only **Approve**
  and **Unapprove** do.
- **Approve again** replaces only that object. **Unapprove** takes it out.
- The bar over each object tells you the state:
  - "Not approved yet."
  - "Approved ...: N images in the official file."
  - "... your choices changed since ... Approve again to update."
- `send` (step 6) sends only the approved objects.

Look at the official set:

```sh
sqlite3 data/cosmic.db "SELECT a.slug, a.approved_on, count(*) FROM approval a JOIN approved_image i USING (slug) GROUP BY a.slug"
```

### 5d. Your decisions: one database, one backup

All your decisions (picks, marks, approvals) are in `data/cosmic.db` (SQLite). It is not in git.

- When `review` stops (Ctrl+C), it writes the backup `docs/decisions.jsonl`: one line per decision.
  **Commit it.** Then git keeps the history.
- Write the backup by hand: `dotnet run --project src -- export`
- `data/cosmic.db` is gone? The next run makes a new one and loads `docs/decisions.jsonl` by itself.
- Look inside: `sqlite3 data/cosmic.db`. Tables: `pick`, `marked`, `approval`, `approved_image`.

### Good to know

- Both pages read `out/image-candidates.json` when `review` starts. So after step 3, stop
  `review` and start it again. After an `agent` run, a reload of the model page is enough.
- When you come back to a page, it reads the saved choices again. The code filter page does not
  do this when it has unsaved changes. Then it tells you.
- Your choices and the official set (`data/cosmic.db`) stay when you run step 3 or step 4 again.

### One object at a time

`build-candidates` writes only the objects you give it. So run it for all objects (it is
offline and takes 2 seconds). Run only the slow `agent` one object at a time:

```sh
dotnet run --project src -- build-candidates      # all 6 objects, once
dotnet run --project src -- agent messier-102     # then messier-40, messier-13, ...
dotnet run --project src -- review                # check, agree, Approve
```

## Step 6: send to BGAPI

First, a dry run. It sends nothing:

```sh
dotnet run --project src -- send --dry-run
```

It reads only the approvals in `data/cosmic.db` (step 5c), plus the facts from `out/messier.json`.
It writes `out/import.json`: the approved objects with their approved images.
Objects that are not approved are not sent.

```sh
jq -r '.objects[] | "\(.slug)  \(.images | length) images"' out/import.json
```

The real send:

```sh
dotnet run --project src -- send
dotnet run --project src -- send --api https://api.example --token-url https://auth.example/.../token
```

- Default API: `https://localhost:44364` (BGAPI from its launch profile).
- Default token URL: `http://localhost:8080/realms/baiganio-dev/protocol/openid-connect/token` (local Keycloak).
- For a host that is not localhost, set `COSMIC_IMPORTER_SECRET` first. On localhost the tool
  uses the public dev secret from the brief.
- The answers go to `out/send-result.json`.

## Cheat sheet

```sh
L=messier-31,messier-42,messier-13,messier-45,messier-102,messier-40
dotnet run --project src                          # 1 facts
dotnet run --project src -- measure-search   $L   # 2 search (web)
dotnet run --project src -- fetch-details    $L   # 2 pages (web)
dotnet run --project src -- build-candidates $L   # 3 filter
dotnet run --project src -- agent            $L   # 4 model (Ollama, hours)
dotnet run --project src -- review                # 5 http://localhost:5199 and /model, then Approve
dotnet run --project src -- send --dry-run        # 6 check, then without --dry-run
```

## When something goes wrong

| You see | Do this |
| --- | --- |
| `cosmic-importer.sln not found` | `cd` to the repo folder |
| `Could not find a part of the path ... downloads` | get the files (step 0) |
| `Not in messier.json: <slug>` | run step 1. Check the slug |
| `Could not find file ... image-candidates.json` | run step 3 |
| Agent: `HttpRequestException` for each image | Ollama does not run. Do step 4a |
| Review page: "address already in use" | another `review` runs. Stop it |
| `Nothing approved yet` in step 6 | approve objects on a review page (step 5c) |
| An object has 0 images in step 3 | step 2 did not run for it. Look at "Searches not on disk" in `docs/images-report.md` |

## Not in git

`downloads/` (about 300 MB) and `out/` are caches. You can download or build them again.
`docs/report.md`, `docs/images-report.md` and `docs/search-measure.md` are written by the
tool. Do not edit them by hand.

Image hosts: `docs/image-hosts.json`. It must match the brief and BGAPI `Cosmic:ImageHosts`.
