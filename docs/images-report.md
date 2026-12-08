# Cosmic: image candidates report (X01 step 9, stage 3)

Written by `dotnet run --project src -- build-candidates`. Do not edit by hand.
Run on 2026-11-28, from the cache only. Candidates: `out/image-candidates.json`.
"Named": the title, the NASA keywords or the page's "Name:" field names the object (D46). Kept images are ranked (D57); dropped ones were thrown away by a rule (D51, D55, D56).

## Candidates per object

| Object | Name | Kept | Named | nasa | esahubble | esawebb | eso | noirlab | Dropped |
|---|---|---|---|---|---|---|---|---|---|
| messier-40 | Messier 40 | 8 | 1 | 0 | 0 | 0 | 3 | 5 | 6 |

## Objects with no candidate

None.

## Objects with no named candidate

None.

## Kept, but the page names only other objects

Open: how to filter them (APPROACH.md, 2026-11-28). The code keeps them for now. 7 of 8 kept images.

| Object | Source | Id | Title | Names on the page | Found by |
|---|---|---|---|---|---|
| messier-40 | eso | ann17066a | All the winners of the 2017 EUCYS Awards | Contest | M40 |
| messier-40 | eso | ann17066b | CAN PAK, winner of the EUCYS special prize for astronomy and space physics, donated by ESO | Contest | M40 |
| messier-40 | noirlab | noao-arct | High resolution spectrum of Arcturus | Arcturus | M40 |
| messier-40 | noirlab | noao-n6027 | Seyfert's Sextet, NGC 6027 | NGC 6027, Seyfert's Sextet | M40 |
| messier-40 | noirlab | noao-procyon | High resolution spectrum of Procyon | Procyon | M40 |
| messier-40 | noirlab | noao-sun | High resolution solar spectrum | Sun | M40 |
| messier-40 | eso | potw2450a | What’s in a nebula’s name? | Gum 40, IC2872, Running Chicken Nebula | M40 |

## Dropped, by reason

| Reason | Count |
|---|---|
| not a real picture (type Collage) | 3 |
| not a real picture (type Simulation) | 2 |
| not a real picture (type Artwork) | 1 |

## Every dropped image

| Object | Source | Id | Title | Dropped by: reason |
|---|---|---|---|---|
| messier-40 | esahubble | opo9724b | Rapid Weather Changes Observed on Mars | rule: not a real picture (type Collage) |
| messier-40 | esahubble | opo1032a | Trans-Neptunian Object (artist's impression) | rule: not a real picture (type Artwork) |
| messier-40 | noirlab | noao0134a | OBAFGKM | rule: not a real picture (type Collage) |
| messier-40 | noirlab | rubin-camera-layout-full | Design of the LSST Camera | rule: not a real picture (type Simulation) |
| messier-40 | noirlab | rubin-science-and-corner-raft-towers-full | Science and Corner Raft Towers | rule: not a real picture (type Simulation) |
| messier-40 | noirlab | noao0003a | Blue spectrum of HD126587 | rule: not a real picture (type Collage) |
