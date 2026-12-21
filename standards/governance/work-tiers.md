# Work tiers

Tier sets oversight for specs and reviews. Record tier in `01-spec.md` and `decisions.md`.

| Tier | Examples | Plan approval |
| --- | --- | --- |
| 1 Low | Bug fix, typo, log text, safe dependency patch | Optional; review still applies |
| 2 Standard | Feature following existing patterns | Buddy + self-review |
| 3 Architecture | Security, new packages/services, contract or schema change, cost, STACK deviation | Architect before implementation |

**Tier 3 triggers** match always-escalate items in decision-guide.md.

Developer leads features at their level; when in doubt, bump tier and escalate early.

**PR reviews:** Human approves PR; agents prepare `08-pr-tldr.md` only.