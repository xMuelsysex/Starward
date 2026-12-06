# Complete Project Obsidian Knowledge Base - Implement Plan

## Checklist

1. Activate task and gather context.
2. Build source indexes:
   - earliest/latest git commit metadata;
   - commit groups by date/month and major touched areas;
   - all active and archived Trellis task directories;
   - spec file list and journal session headings.
3. Create/update Obsidian structure:
   - `Project Timeline/`
   - `Long-term Memory/`
   - `Study Notes/`
   - `Sources/`
4. Write source indexes:
   - `Sources/Commit Index.md`
   - `Sources/Task Index.md`
   - `Sources/Spec Index.md`
5. Write timeline notes:
   - Git timeline.
   - Trellis task timeline.
   - Feature/release timeline.
6. Write domain long-term memory notes.
7. Write period study notes.
8. Update `00-Index.md` with all new links.
9. Validate:
   - obsolete local memory references should not appear in generated notes.
   - `git diff --check -- docs/knowledge .pi/project/tasks/06-04-build-complete-project-obsidian-knowledge-base`.
10. Mark PRD acceptance criteria.

## Validation Commands

```powershell
```

```powershell
git diff --check -- "docs/knowledge" ".pi/project/tasks/06-04-build-complete-project-obsidian-knowledge-base"
```

## Notes

- This is documentation-only. Do not run source builds unless source files are changed.
- Do not commit unless explicitly requested.
