# Third-Party Notices

This repository includes or builds against third-party components that require separate review before binary redistribution.

Current areas requiring notice handling:

- Helix Core C/C++ API (`p4api`)
- OpenSSL runtime and build artifacts
- Native libraries copied into application release packages

B4U uses a source-first distribution model:

- wrapper source and build scripts stay in the repository,
- vendor SDK payloads are fetched during local setup,
- binary releases must include the license texts and notices required by the exact third-party artifacts distributed with that release.
