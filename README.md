# Don't Watch Without Me

Show who wants to watch a movie, series, or episode together on your Jellyfin server.

## Compatibility

| Client | Eye button |
| --- | --- |
| Jellyfin Web served by Jellyfin Server 12.4 | Supported target |
| Official Jellyfin mobile apps on Android and iOS | Expected to work through their embedded web interface. On-device verification is pending. |
| Official Jellyfin app on Google TV and Fire TV / Fire TV Stick | Requires native client support. |

Install a Jellyfin 12-compatible version of [File Transformation](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation) to load the controls into Jellyfin Web.

## Install from the Jellyfin catalog

A published release is required for the catalog URL to resolve.

1. In Jellyfin, open **Dashboard → Plugins → Repositories**.
2. Add the File Transformation repository using `https://www.iamparadox.dev/jellyfin/plugins/manifest.json`. Install **File Transformation** from the catalog.
3. Add **Don't Watch Without Me** using this repository URL:

   ```text
   https://github.com/dcp3450/jellyfin-dont-watch-without-me/releases/latest/download/manifest.json
   ```

4. Open the plugin catalog, install **Don't Watch Without Me**, and restart Jellyfin.
5. Reload Jellyfin Web or fully close and reopen the mobile app. Open a movie, series, or episode and look for the eye beside **Play** or **Resume**.

## Use

1. Select the **eye** on an item's details page.
2. Select the users you want to watch with, then choose **Save**.
3. Reopen the eye to change the selection. To remove your request, choose **Clear** and then **Save**. Choose **Cancel** to discard changes.

An active request highlights the eye for accounts that can see the request. The caption shows **Alex wants to watch this with Sarah and Jamie**. Selecting users adds their names to the shared caption. It does not send a private invitation. Requests are item-specific, so a series and its episodes can have separate requests. Other users can add or remove their own requests independently. Playback stays available.

The picker includes enabled accounts with access to the item, including accounts hidden from Jellyfin's sign-in screen. Signed-in users with access to the item can see its shared captions. Requests are stored in `watch-together.json` in Jellyfin's data directory.

Open **Watch Together** from the top-right user menu or the left navigation in Jellyfin Web. **Requested for me** shows titles where someone selected you and groups requesters by title. **My requests** shows the titles you've requested and the viewers you selected. Select a title to open its details, where you can play it or edit your request with the eye button.

## Install a ZIP manually

Install File Transformation and stop Jellyfin. Extract the plugin ZIP into its own folder under the Jellyfin plugins directory (for example `plugins/Don't Watch Without Me_0.1.0.0`). Start Jellyfin and reload the client. If the eye is missing, confirm both plugins are enabled and check the Jellyfin log for File Transformation registration errors.

## Build from source

With the .NET 10 SDK:

```sh
dotnet build src/Jellyfin.Plugin.WatchTogether.csproj -c Release
```

Run `python scripts/package.py` to generate the install ZIP and catalog manifest in `dist/`.

## Release

In each version bump PR, add a section to [CHANGELOG.md](CHANGELOG.md) using the four-part version in the project file. Summarize the user-visible changes since the previous release. Packaging uses that section for the Jellyfin catalog release notes.

List repository-relative paths under **Files created**, **Files edited**, and **Files deleted**. Compare the previous release tag with the version bump branch using `git diff --name-status --no-renames <previous-tag> HEAD` after committing the release changes. Use `None` for an empty list. For the initial release, use the tracked files in the first tag as the baseline.

Tagged builds include all published versions listed in the changelog. Keep their release manifests and ZIPs available so packaging can preserve each version's download metadata. To regenerate the catalog manifest for an existing release, run `python scripts/package.py --backfill <release-tag>`. This writes `dist/manifest.json` for review.

The [Build plugin workflow](https://github.com/dcp3450/jellyfin-dont-watch-without-me/actions/workflows/build.yml) validates changes to `develop`. A matching version tag triggers publication.

1. After merging the release changes, confirm the build passed for the commit you intend to release. From a local clone with `origin` pointing at this repository, fetch the updated branch and tag that commit:

   ```sh
   git fetch origin develop --tags
   git tag v0.1.0.0 origin/develop
   git push origin refs/tags/v0.1.0.0
   ```

   For later releases, use the four-part version in the project file and push a new tag for each release.
2. Confirm the tag run succeeds and [GitHub Releases](https://github.com/dcp3450/jellyfin-dont-watch-without-me/releases) lists both `watch-together-0.1.0.0.zip` and `manifest.json`. The manifest should point to the published ZIP and report `12.4.0.0` as the target ABI for this release.
3. Open the manifest URL in [Install from the Jellyfin catalog](#install-from-the-jellyfin-catalog) and confirm it serves JSON. Add that URL to a Jellyfin 12.4 server with File Transformation and install the plugin from the catalog. After restarting, verify the eye and shared caption with two accounts.

The eye glyph is Google's [Material Icons Visibility](https://github.com/google/material-design-icons/blob/master/src/action/visibility/materialicons/24px.svg), distributed under [Apache License 2.0](https://github.com/google/material-design-icons/blob/master/LICENSE).
