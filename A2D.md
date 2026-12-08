# Agents 2 Developer (A2D)

A shared inbox from the AI agents to the developer. Work that comes from the
platform (`BaiGanio/baiganio-platform`) or that was noticed off the current path is logged
here, so a new session sees it. Delete an entry when it is done or becomes an issue.

Format: topic headers, dated lines under them.

---

## Platform contract (from `docs/briefs/cosmic-origins.md`)

- 2026-12-08 `send --fresh`: call `DELETE /api/cosmic/objects?all=true`, then import the approved
  set. Only `--fresh` may call the delete-all; a plain `send` never deletes. Without `all=true`
  BGAPI answers 400. Brief "Works when" 6. Plan D25 (BaiGanio/baiganio-platform#7). Works only
  after BGAPI builds the endpoint (BGAPI board #1661).
- 2026-12-08 `send` adds 3 image fields that are already in `data/cosmic.db`: `title` (max 300),
  `released` (`yyyy-MM-dd`), `aboutObject` (`names`, `types`, `distance`, `constellations`,
  `categories`). The code calls the box `about`; the wire name is `aboutObject`. Approve objects
  approved before 2026-11-28 again first. Brief "Works when" 7, `cosmic.schema.json` image.
  Plan D26, D27 (BaiGanio/baiganio-platform#8, #9). BGAPI drops them until it stores them.
