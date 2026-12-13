# Deployment branches

- `map-hosting`: Railway source branch for the existing production resil.me service.
- `shockbyte-build`: GitHub Actions uploads only `rust-plugin/TalkingNpc.cs` and `rust-plugin/REItemStudio.cs` to the private Rust build server. The workflow keeps backup copies and verifies file transfers. It does not compile or reload the plugins.

Set the repository variable `SHOCKBYTE_AUTOPUSH` to `false` to pause build-server uploads. Keep connection credentials in the GitHub Environment, not in this repository.

Do not switch production to `trunk` until the production website changes have been merged there and the combined build has been verified.

In Railway, apply any pending Source settings before testing an automatic deployment.
