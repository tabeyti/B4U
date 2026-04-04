# Third-Party Notices

This repository includes or builds against third-party components that require separate review before binary distribution.

Current areas requiring explicit notice handling:

- Helix Core C/C++ API (`p4api`)
- OpenSSL 1.1.1 runtime and build artifacts
- any additional native libraries copied into `B4U.Perforce/Native`

The current distribution direction for `B4U` is source-first:

- keep wrapper source and build scripts in the repository
- fetch vendor SDK payloads during local setup
- document redistribution obligations before shipping binary releases

This notice will be expanded as release packaging is finalized.
