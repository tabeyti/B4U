# Documentation Policy

B4U documentation has two maintained audiences:

- `docs/src/content/docs/` is published customer documentation. It explains shipped behavior, configuration, workflows, limitations, and troubleshooting without implementation detail or roadmap promises.
- `engineering/` is repository-facing documentation for developers and code reviewers. It explains current architecture, extension points, validation, and durable technical decisions.

Agent instructions under `AGENTS.md` and `agents/` are operational context, not human documentation.

## Lifecycle Rules

Before adding a document, identify its audience, task, canonical location, and retirement condition.

- Shipped user behavior belongs in customer documentation.
- Current implementation guidance belongs in an engineering guide.
- A durable choice with meaningful alternatives belongs in `engineering/decisions/`.
- Active work, milestones, open questions, and feature requests belong in issues or project tracking.
- Investigation output and session notes belong in ignored scratch storage.
- Completed plans, migration journals, and superseded designs should be removed after durable knowledge is extracted. Git history is the archive.

Customer pages may contain a **Known limitations** section when the limitation changes how a user works today. They must not contain TODO lists or speculative enhancements.

## Maintenance

- Prefer updating an existing canonical page over creating another overview.
- Keep one navigation source for the published site: `docs/src/data/docsNavigation.ts`.
- Check local Markdown links and run the Astro build after documentation changes.
- Remove empty, redirect-only, and duplicate pages unless preserving an external URL requires an explicit redirect.
