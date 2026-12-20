# Contributing to Solar Editor

[Open a ticket](https://github.com/Salutatorian/solar-editor/issues/new/choose) for a bug or an idea. Include your operating system, CPU type, app version, the example you opened, and the smallest sequence that reproduces the problem. Say what you expected and what happened. Remove addresses, private project details, location data and account information before attaching screenshots or a sample file.

For a new panel or attachment, link the supplier drawing for the exact model. Distinguish confirmed dimensions from inferred values. Do not include third-party photographs or drawings without redistribution rights.

## Code changes

Use the build commands in [README](README.md). Include a regression test for a geometry or wiring fix. Check both frame orientations and save and reopen a small project. Keep changes to portable controls under `Portable/`. The two front ends compile the same project model and geometry. Shared logic split out of the Windows controls lives under `Shared/`.

Open a pull request explaining the user-visible change and what you tested. Include an example screenshot for rendering or UI changes.

## Releases

The [desktop workflow](https://github.com/Salutatorian/solar-editor/blob/main/.github/workflows/windows-release.yml) builds on the main branch. A version tag such as `v0.8.0` also publishes GitHub release downloads after the checks pass on every target. Bump the versions in both project files together. The two loose Windows executables support the in-app updater. The archives include examples and notices.
