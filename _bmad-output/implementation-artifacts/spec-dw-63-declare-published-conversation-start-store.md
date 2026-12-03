---
title: 'Declare the Conversation-start store in the published Projects AppHost'
type: 'bugfix'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The published AppHost model omitted the named Redis state component used by ConversationStartSetupProjectionHandler.

**Approach:** Declare the named component in standard publish mode and reference it only from the Projects sidecar. Leave ordinary run and test fixture composition intact.

</frozen-after-approval>

## Implementation Notes

Standard publish mode now binds the Redis setup store only to Projects and publishes a scoped Dapr component file beside the Aspire manifest. The manifest references that file, which carries the configured Redis host and the required key prefix.

The CI=true Integration.Tests Release build passed with EventStore 5.8.0 and zero warnings or errors. The publish-mode topology test checks the emitted definition. The real AppHost publisher exited zero, emitted a component path used only by the Projects sidecar, and retained the non-default Redis endpoint, keyPrefix=name and Projects-only Dapr scope.

## Review Triage Log

- Fixed the generic manifest encoder’s omission of component metadata by rendering a concrete Dapr definition and referencing it with localPath.
- Added a non-default host and the prefix and scope assertions, and ran the actual manifest publisher.
