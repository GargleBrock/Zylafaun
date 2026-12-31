# Third-party code vendored for the native host

- `clap/` — the CLAP plugin API headers, verbatim from
  https://github.com/free-audio/clap at tag **1.2.10** (`include/clap/*`).
  MIT license, full text in `CLAP-LICENSE`. Header-only; nothing to build.
  To upgrade: download the new tag's zip, replace this folder's contents,
  update the tag named here, and rebuild `ZyClapHost.dll`.
