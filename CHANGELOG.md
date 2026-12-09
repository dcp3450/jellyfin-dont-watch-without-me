# Changelog

## 0.2.2.0

- Restricted watch request captions to the requester and selected viewers who can access the title.
- Removed accounts hidden from Jellyfin's sign-in screen from the viewer picker. Hidden accounts can still send requests to viewers they select.
- Included the plugin's MIT license in the release ZIP alongside the Material Icons license.

### Files created

None.

### Files edited

- `CHANGELOG.md`
- `README.md`
- `scripts/package.py`
- `src/Jellyfin.Plugin.WatchTogether.csproj`
- `src/WatchTogetherController.cs`

### Files deleted

None.

## 0.2.1.1

- Added a custom teal eye and play-button thumbnail for the Jellyfin plugin catalog and installed plugin card.

### Files created

- `assets/plugin-thumbnail.png`

### Files edited

- `CHANGELOG.md`
- `scripts/package.py`
- `src/Jellyfin.Plugin.WatchTogether.csproj`

### Files deleted

None.

## 0.2.1.0

- Made **Watch Together** accessible from the top-right user menu in Jellyfin Web, including layouts where the left navigation is hidden.

### Files created

None.

### Files edited

- `CHANGELOG.md`
- `README.md`
- `src/Jellyfin.Plugin.WatchTogether.csproj`
- `src/client.js`

### Files deleted

None.

## 0.2.0.0

- Added **Watch Together** to Jellyfin Web's left navigation. **Requested for me** groups people who requested a title with you, and **My requests** lists the titles you've requested and the viewers you selected. Choose a title to open its Jellyfin details page.
- Jellyfin's **Revision History** now retains earlier releases and their notes when a new version is published.

### Files created

None.

### Files edited

- `CHANGELOG.md`
- `README.md`
- `scripts/package.py`
- `src/Jellyfin.Plugin.WatchTogether.csproj`
- `src/RequestStore.cs`
- `src/WatchTogetherController.cs`
- `src/client.js`

### Files deleted

None.

## 0.1.2.0

- Fixed the active eye icon so it matches the teal request caption. The inactive eye is white.
- Simplified the request dialog to **Save**, **Clear**, and **Cancel**. To remove a request, choose **Clear** and then **Save**.

### Files created

None.

### Files edited

- `CHANGELOG.md`
- `README.md`
- `src/Jellyfin.Plugin.WatchTogether.csproj`
- `src/client.js`

### Files deleted

None.

## 0.1.1.0

- The eye icon is white when inactive and matches the request caption when active.
- Saving without selecting any viewers removes your request. Previously saved empty requests no longer activate the eye.
- The Jellyfin catalog now shows the notes for the published version.

### Files created

- `CHANGELOG.md`

### Files edited

- `README.md`
- `scripts/package.py`
- `src/Jellyfin.Plugin.WatchTogether.csproj`
- `src/RequestStore.cs`
- `src/client.js`

### Files deleted

None.

## 0.1.0.0

- Added shared watch requests for movies, series, and episodes in Jellyfin Web.
- Added a viewer picker and a shared caption showing who wants to watch together.

### Files created

- `.github/workflows/build.yml`
- `.gitignore`
- `LICENSE`
- `MATERIAL-ICONS-LICENSE.txt`
- `README.md`
- `scripts/package.py`
- `src/Jellyfin.Plugin.WatchTogether.csproj`
- `src/Plugin.cs`
- `src/RequestStore.cs`
- `src/WatchTogetherController.cs`
- `src/client.js`

### Files edited

None.

### Files deleted

None.
