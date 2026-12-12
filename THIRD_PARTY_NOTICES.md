# Third-Party Notices

B4U's MIT license covers project-owned source. Third-party packages, vendor libraries, and assets retain their applicable license terms.

Current areas requiring notice handling:

- The checked-in `native/perforce_native.dll` identifies its Perforce P4 C/C++ API as `P4API/NTX64/2025.2/2907753`. Confirm the license and any additional notices for that SDK before public distribution. [Perforce P4 API license statements](https://help.perforce.com/helix-core/apis/p4api/current/Content/P4API/license.statements.html)
- The Windows release workflow uses OpenSSL 1.1.1w. This product includes software developed by the OpenSSL Project for use in the OpenSSL Toolkit and cryptographic software written by Eric Young (eay@cryptsoft.com). [OpenSSL 1.1.1w license](third-party-licenses/OpenSSL-1.1.1w.txt)
- The repository includes local builds of [Dock](https://github.com/wieslawsoltes/Dock) and [NodifyAvalonia](https://github.com/BAndysc/nodify-avalonia). [Dock license](third-party-licenses/Dock.txt), [NodifyAvalonia license](third-party-licenses/NodifyAvalonia.txt)
- The HotAvalonia and ReactiveUI SourceGenerators packages under `packages/` include their license files. Review the release dependency graph for any additional notices required by the bundled runtime packages.
- The header of `shaders/groovy-seizure.glsl` refers to an earlier spiral. Confirm its provenance and license before distributing it publicly.

B4U uses a source-first distribution model:

- wrapper source and build scripts stay in the repository,
- vendor SDK payloads are fetched during local setup,
- binary releases must include the license texts and notices required by the exact third-party artifacts distributed with that release.
