# FoundationStrip

Read the standards in `../Quy Tac Trien Khai Addin` before changes. Source, tests, docs and scripts for this add-in stay inside this directory. Use existing Manager/Reader contracts and the Axis theme; never modify another add-in to implement this one.

User-approved scope and geometry rules are in `docs/SPEC.md`. Target AutoCAD 2021 / net48 / x64. Keep stable `FSMOPEN`, `FSMACTION` and Palette GUID. Only FSMOPEN is pinned. Do not publish into `_Installed` or change catalog by hand.

Build and test using `tools/Build.ps1` and `tools/Test-Native.ps1`. Native tests only use their owned fixture under workspace `.tools/test-runs/<run-id>`; never use project DWGs as test inputs. Package to warehouse `_Development/FoundationStrip/versions/<version>/build-<fingerprint>` with manifest and source patch, never overwrite a sealed build. Report GUI/Manager checks honestly.
