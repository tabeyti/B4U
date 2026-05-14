# Reaction Emoji Bridging: Swarm ↔ B4U

## Problem Statement

Swarm uses [Gemoji](https://github.com/github/gemoji) as its emoji system for comment
reactions. The reaction API accepts gemoji string keys (e.g. `"thumbsup"`, `"heart"`) and
returns them in the same format. Swarm admins can configure different emoji providers and
even add custom emojis to Gemoji.

B4U renders icons via FontAwesome (through Optris.Icons.Avalonia). We need a reliable
mapping from Swarm's gemoji keys to FontAwesome icon keys, and we need to handle cases
where:

1. A Swarm server has emojis we don't recognize.
2. Our hardcoded picker shows emojis the server doesn't support.
3. Different Swarm instances may have different emoji sets.

## Current Implementation

### What we have

- **`ReactionEmojis`** (`B4U/Models/CodeReview/CommentReaction.cs`): Static mapping of
  8 hardcoded gemoji keys → FontAwesome icon keys. Falls back to `fa-face-smile` for
  unknown emojis.
- **Picker UI**: Hardcoded 8-button flyout in XAML (thumbsup, thumbsdown, heart, tada,
  laugh, confused, rocket, eyes).
- **API layer**: `AddCommentReactionAsync` / `RemoveCommentReactionAsync` send the gemoji
  string key. No validation against server-supported emojis.

### What Swarm provides

- **Reaction API** (`POST /api/v11/comments/{id}/addReaction`): Accepts
  `{"reactions": {"<gemoji_key>": "<username>"}}`. The API docs only document `thumbsup`
  as an example but the structure is generic.
- **Emoji configuration**: `emoji_path` setting in `config.php` controls where Gemoji
  images are stored on the server (`SWARM_ROOT/public/vendor/gemoji/images` by default).
- **No discovery API**: There is **no API endpoint** to list available emojis or query the
  server's emoji configuration. The Swarm web UI hardcodes its own picker set in
  JavaScript.

## Analysis of Options

### Option A: Static Mapping (Current Approach, Refined)

Keep a curated static mapping of gemoji keys → FontAwesome icons.

**Pros:**
- Zero network cost, no additional API calls.
- Works offline and is deterministic.
- Simple to maintain and test.

**Cons:**
- Cannot discover server-specific custom emojis.
- Picker may show emojis the server doesn't have (graceful degradation — Swarm still
  accepts the key, it just won't render an image on the web UI if Gemoji isn't installed).

**Refinement over current:**
- Expand the mapping from 8 to ~30 of the most common Gemoji keys (the Gemoji 3.x set
  has ~1,800 entries, but most users only use a small subset).
- Use a `Dictionary<string, string>` for O(1) lookup instead of a switch expression.
- Make the picker data-driven from the mapping, not hardcoded in XAML.

### Option B: Scrape the Swarm Emoji Picker

Fetch the Swarm web page and parse the emoji picker's HTML/JS to extract available emojis.

**Pros:**
- Discovers exactly what the server supports.

**Cons:**
- Fragile: depends on Swarm's internal HTML structure which changes between versions.
- Requires an authenticated web session (different from API auth).
- High complexity for marginal gain.

**Verdict: Reject.** Too fragile and over-engineered.

### Option C: Probe the Gemoji Image Endpoint

Attempt to fetch `{swarm_url}/vendor/gemoji/images/emoji/unicode/{name}.png` for each
candidate emoji to see if the server has it.

**Pros:**
- Discovers actual server availability.

**Cons:**
- N HTTP requests per emoji (could be 30+ on startup).
- Depends on Gemoji being installed and the path being default.
- Race condition if admin changes config mid-session.

**Verdict: Reject.** Too many requests, too fragile.

### Option D: Hybrid — Static Core + Graceful Unknown Handling

Use a comprehensive static mapping as the source of truth for our picker, but handle
unknown emojis received from Swarm responses gracefully.

**Pros:**
- Covers 99% of real-world usage with zero extra network traffic.
- Unknown emojis from server responses display with a sensible fallback icon.
- Picker only shows emojis we can render well.
- Easy to extend when users report missing emojis.

**Cons:**
- Very rare custom server emojis won't appear in our picker (but will display as fallback
  if another user adds them via the web UI).

**Verdict: Recommended.**

## Recommended Plan: Option D (Hybrid Static + Graceful Fallback)

### Phase 1: Refactor the Mapping Layer

**Goal:** Replace the hardcoded switch + XAML picker with a data-driven mapping.

1. **Create `EmojiMapping` model** (`B4U/Models/CodeReview/EmojiMapping.cs`):
   ```csharp
   public sealed record EmojiMapping(
       string GemojiKey,       // "thumbsup"
       string IconKey,         // "fa-thumbs-up"
       string Label,           // "Thumbs Up"
       string Category);       // "Smileys", "Gestures", "Objects"
   ```

2. **Create `EmojiRegistry` static class** (`B4U/Models/CodeReview/EmojiRegistry.cs`):
   - `IReadOnlyDictionary<string, EmojiMapping> All` — full mapping (~30 entries).
   - `IReadOnlyList<EmojiMapping> PickerEmojis` — curated subset for the picker UI
     (8–12 most useful).
   - `string GetIconKey(string gemojiKey)` — returns mapped icon or fallback.
   - `string FallbackIconKey` = `"fa-face-smile"`.

3. **Populate with common Gemoji → FontAwesome mappings:**

   | Gemoji Key | FontAwesome Key | Label |
   |---|---|---|
   | thumbsup | fa-thumbs-up | Thumbs Up |
   | thumbsdown | fa-thumbs-down | Thumbs Down |
   | heart | fa-heart | Heart |
   | tada | fa-gift | Celebration |
   | laugh | fa-face-laugh-squint | Laugh |
   | confused | fa-face-meh | Confused |
   | rocket | fa-rocket | Rocket |
   | eyes | fa-eye | Eyes |
   | fire | fa-fire | Fire |
   | 100 | fa-hundred-points | 100 |
   | clap | fa-hands-clapping | Clap |
   | thinking | fa-brain | Thinking |
   | pray | fa-hands-praying | Pray |
   | check | fa-circle-check | Check |
   | x | fa-circle-xmark | X |
   | warning | fa-triangle-exclamation | Warning |
   | bulb | fa-lightbulb | Idea |
   | pin | fa-thumbtack | Pin |
   | star | fa-star | Star |
   | wave | fa-hand | Wave |

   *Note: Verify each FA key exists in Optris.Icons.Avalonia before committing.*

4. **Retire `ReactionEmojis` static class** — replace all references with `EmojiRegistry`.

### Phase 2: Data-Driven Picker UI

**Goal:** Generate the picker flyout from `EmojiRegistry.PickerEmojis` instead of
hardcoded XAML buttons.

1. **Expose `PickerEmojis` on the ThreadsViewModel** (or a shared service) so the XAML
   can bind to it.
2. **Replace hardcoded picker buttons** with an `ItemsControl` bound to `PickerEmojis`:
   ```xml
   <ItemsControl ItemsSource="{Binding PickerEmojis}">
       <ItemsControl.ItemsPanel>
           <ItemsPanelTemplate>
               <WrapPanel Orientation="Horizontal" />
           </ItemsPanelTemplate>
       </ItemsControl.ItemsPanel>
       <ItemsControl.ItemTemplate>
           <DataTemplate x:DataType="crm:EmojiMapping">
               <Button Tag="{Binding GemojiKey}"
                       Click="OnReactionPickerItemClicked"
                       Theme="{StaticResource BorderlessButton}"
                       Padding="6" ToolTip.Tip="{Binding Label}">
                   <i:Icon Value="{Binding IconKey}"
                           FontSize="{DynamicResource SemiFontSizeHeader5}" />
               </Button>
           </DataTemplate>
       </ItemsControl.ItemTemplate>
   </ItemsControl>
   ```
3. This eliminates all 6 duplicated picker blocks across the XAML (Overview root, Overview
   reply, File root, File reply, Diff overlay root, Diff overlay reply).

### Phase 3: Graceful Unknown Handling

**Goal:** When Swarm returns a reaction with a gemoji key we don't have mapped, display it
with a fallback icon instead of crashing or hiding it.

This is **already implemented** — `ReactionEmojis.ToIconKey` returns `fa-face-smile` for
unknown keys. After the refactor, `EmojiRegistry.GetIconKey` will do the same.

Additionally:
- Log a warning when an unmapped emoji is encountered (once per key per session) so we can
  add mappings for commonly seen ones.
- Consider showing the raw gemoji key as tooltip text for unmapped emojis.

### Phase 4 (Future/Optional): Server-Aware Discovery

If a future Swarm version adds an emoji listing API, or if we find a reliable lightweight
probe:

1. Add `ISwarmService.GetAvailableEmojisAsync()` → `List<string>`.
2. Filter `EmojiRegistry.PickerEmojis` to only show server-supported ones.
3. Cache the result per-session (emoji config rarely changes).

This phase is **not needed now** and should only be pursued if user feedback indicates the
static mapping is insufficient.

## Migration Checklist

- [ ] Create `EmojiMapping` record and `EmojiRegistry` static class
- [ ] Verify all FontAwesome icon keys exist in Optris.Icons.Avalonia
- [ ] Replace `ReactionEmojis` references with `EmojiRegistry`
- [ ] Expose picker data on ViewModel
- [ ] Replace hardcoded picker XAML with data-driven template (all 6 locations)
- [ ] Add unmapped-emoji warning logging in `ParseReactions`
- [ ] Write unit tests for `EmojiRegistry.GetIconKey` (mapped, unmapped, null)
- [ ] Update the public code review documentation.

## Risk Assessment

| Risk | Likelihood | Impact | Mitigation |
|---|---|---|---|
| FA icon key doesn't exist | Medium | Low | Verify at dev time; fallback renders gracefully |
| Server has custom emojis | Low | Low | Fallback icon + tooltip shows raw key |
| Gemoji project changes keys | Very Low | Low | Our mapping is additive, not breaking |
| Picker shows unsupported emoji | Low | None | Swarm API accepts any string; web UI just won't render the image |

## Current Status: Swarm-Compatible Emoji Images

The implementation no longer maps Swarm reactions to FontAwesome icons. B4U now follows the Swarm web-client approach more directly:

1. Swarm reaction keys such as `1fae1` are treated as the canonical emoji identity.
2. `ReactionEmojis` converts unicode emoji strings to image-code form when needed and builds jsDelivr URLs for `emoji-datasource-apple/img/apple/64/{code}.png`.
3. `ReactionEmojiRegistry` loads `emoji-datasource-apple/emoji.json` to populate the picker dynamically instead of hardcoding the picker in XAML.
4. `EmojiImage` downloads the Apple PNGs and caches them in memory and on disk under the user's local app-data folder.
5. Reaction badge clicks use current-user ownership: clicking your existing reaction removes it; otherwise the click adds that reaction.

There is still no Swarm API that exposes an emoji registry. The practical registry source is the same npm emoji datasource Swarm's bundled web UI uses.
