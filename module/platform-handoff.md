# Projects Platform registration handoff — pending

This is the Projects owner handoff for Platform 10.2 (enroll Projects) and the
Projects dependency of Folders Story 1.17 (Platform acceptance). It records
existing wiring and exact hosted evidence. It does not select or approve a
hosted tuple, qualify a released image, or authorize staging.

## Source and package identities

| Evidence scope | Folders | Projects | Platform |
| --- | --- | --- | --- |
| Inspected Folders checkout and its direct gitlinks | `cf85cf433edbf56ec0c19e23ca1323d4cc740489` (local HEAD) | `d4c5d47a7d9850e4f83a2b53f91ac28c68a30556` | `cc6e18ef28aa5317030eba893dc66e6cfd084d37` |
| Projects Story 7.1 candidate and its direct gitlinks | `c26184fcc8625d2e532b16e92ac1b2b144521928` | `5a42aabc6b35186d180b66dd04e0ca26a3cf3f1d` | `48560933950907204433377fb590fd4858aa01a7` |

These scopes describe the named checkout and its direct dependencies. Platform's
own owner gitlinks differ, so neither row establishes a composed hosted tuple.
The Projects candidate pins Builds
`b25188c36e607bf5827d43ca0dfb1ee3bbd039c2` and its Platform revision selects
Builds catalog `dd4b4864bc44cdde05e9273b1654eeaef56befde`. The latter selects
Folders 2.3.2 and Projects 2.1.1. The inspected Projects `d4c5d47a` source
pins Builds `2e144992d41844c50959b2de8ed8eb58ce390c00` and CLI `6.12.1`.
Platform `cc6e18ef` instead records Folders 2.6.1 at
`16a73a080c64ea6d72bd1e07e8003ab51907e4c9` and Projects 2.2.0 at
`78718eb986195774975e1c1badb3377d21abd40b` in its
[released declaration provenance](https://github.com/Hexalith/Hexalith.Platform/blob/cc6e18ef28aa5317030eba893dc66e6cfd084d37/src/Hexalith.Platform.Composition/Declarations/provenance.json).
These version selections do not prove which owner DLLs an image contains.

The Projects release/deployment maintainer owns this handoff. Platform
maintainer `@jpiquot`, the Builds maintainer and both module owners must agree
on one exact source graph, tool/catalog selection and release provenance before
they can accept it. No registration sign-off has been recorded here.

## Existing registration and remaining proof

| Area | Observed wiring | Receipt needed and owner |
| --- | --- | --- |
| Executable | The [owner declaration](hexalith.module-manifest.v2.json) enables `projects/domain` with appId and resourceId `projects`. Both Platform revisions map it to `src/Hexalith.Projects.Server/Hexalith.Projects.Server.csproj`. | Projects and Platform maintainers attach the resolved executable and owner declaration identities for the selected graph. |
| Image and configuration | Platform `48560933` has no Projects image binding. At `cc6e18ef`, the complete runner maps `projects/domain` to `registry.hexalith.com/projects`, but the bounded Projects topology uses the executable. The Projects Server enables SDK container publishing and the owner has `scripts/publish-containers.py`. | Projects release maintainer and Platform attach the approved lane and retained OCI digest, base image and target architecture, configuration/profile and manifest digests, exact resolved signed Folders Client/Contracts packages and the DLL identities in the image. Keep package identities and actually loaded assets distinct. |
| Gateway | The module binds EventStore POST callbacks on the `projects-domain` interface. `PlatformGatewayConfiguration` filters out unselected appIds. | Projects and Platform verify the selected EventStore tenant, domain `projects`, registration version, appId `projects`, and the declared method/path set. Retain selected/unselected proof. The hosted tenant and registration version have not been verified. |
| Identity and receiver ACL | `PlatformLocalProfile.BindProjects` pairs local app-channel tokens, propagates the human-authority receipt key, and disables anonymous development bearer access. The declaration specifies callback grants and workload issuer and bound-stream proof inputs. | Projects and Platform identity owners prove the protected workload issuer, receiver JWT, peer/operation grants, EventStore public trust for bound-stream and owner-authority calls, and deny-by-default Dapr mTLS on the selected graph. Keep references and metadata only. |
| State and subscriptions | Platform local composition supplies scoped `statestore` and separately models `projects-conversation-start-setup`. Changing `Projects:StateStore:StateStoreName` cannot redirect the hard-coded names. The declared domain server has no subscription or dead-letter route to register. | Projects and Platform prove both scoped state components and actual read/write behavior. Do not count the separately owned worker subscriptions as enrolled by this declaration. |
| Smoke, critical flow and recovery | The declaration names `project-advisory-resolution` but has an empty smoke list and no recovery/fence hooks. The Story 7.1 native suite is separate evidence. | Projects and Platform attach executable smoke and critical-flow E2E coverage and review the applicable recovery envelope. Ordinary CLI readiness, policy acceptance, SM-2/debug and verified teardown are pending. |

See the [composition bindings at cc6e18ef](https://github.com/Hexalith/Hexalith.Platform/blob/cc6e18ef28aa5317030eba893dc66e6cfd084d37/src/Hexalith.Platform.Composition/PlatformServerBindings.cs),
[bindings at 48560933](https://github.com/Hexalith/Hexalith.Platform/blob/48560933950907204433377fb590fd4858aa01a7/src/Hexalith.Platform.Composition/PlatformServerBindings.cs)
and [owner declaration guidance](README.md).

## Hosted receipts

| Gate | Exact scope and result | Owner and next action |
| --- | --- | --- |
| Projects CI | [Run 47188475198](https://github.com/Hexalith/Hexalith.Projects/actions/runs/47188475198) passed on `5a42aabc`. At `d4c5d47a`, [run 47576291072](https://github.com/Hexalith/Hexalith.Projects/actions/runs/47576291072/job/145850250061) failed in shared skill renderer validation before product CI. | Projects release maintainer to route the delivery failure to Hexalith.CiCd and retain passing product CI for the selected SHA. |
| G-6 | [Run 47255679907, attempt 1](https://github.com/Hexalith/Hexalith.Projects/actions/runs/47255679907/job/144784042997) qualified `5a42aabc` on Dapr 1.19.2. [Artifact 15805629953](https://github.com/Hexalith/Hexalith.Projects/actions/runs/47255679907/artifacts/15805629953) matches the [Story 7.1 owner sign-off](../_bmad-output/implementation-artifacts/evidence/epic7/7.1-g6-sign-off-47255679907.json). It is exact-source evidence, not hosted acceptance. The older `78718eb9` pass does not transfer, and G-6 was skipped at `d4c5d47a`. | Projects and the G-6, Builds and Platform owners record applicability to the final graph. Any changed revision or qualification tuple needs a fresh matching receipt. |
| Managed AppHost | Run 47255679907 failed on `5a42aabc` in both [attempt 1](https://github.com/Hexalith/Hexalith.Projects/actions/runs/47255679907/job/144789120082) and [attempt 2](https://github.com/Hexalith/Hexalith.Projects/actions/runs/47255679907/job/145597322158). No managed AppHost E2E receipt was retained. The job was skipped on `d4c5d47a`. | Projects owns package-mode ordinary startup and Playwright outcomes. Hexalith.CiCd owns workflow delivery and [receipt retention](https://github.com/Hexalith/Hexalith.CiCd/issues/18). On the resulting exact SHA, retain readiness, passing browser phase results and exact teardown. |

No passing CI or G-6 result from a different SHA fills a gap. Story 1.17 remains
open. Folders remains `V1Only`, T0 is unset, and activation authority is null.
No staging, deployment, route change or tracker transition follows from this
record.
