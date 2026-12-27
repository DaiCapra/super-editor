---
name: before-and-after
description: Take screenshots or recordings of Super Editor and add them to a GitHub pull request as a before/after or preview block. Use when a PR changes something that shows on screen.
---

# Show a change in a pull request

Changed from the `before-and-after` skill by James Clements for Super Editor. Its license is in `LICENSE`.

Run everything from the repo's root in Bash. Everything goes in `shots/`, which git ignores, with no spaces in the names.

## 1. Take the shots

`CLAUDE.md`, under "Seeing the editor", lists the options that say what a picture shows.
Build once and start the program itself, which is quicker for several shots:

```bash
dotnet build src/SuperEditor -c Release
src/SuperEditor/bin/Release/net10.0/SuperEditor.exe samples/crypt \
  --select door/handle --ticks 30 --size 1600x900 --screenshot shots/handle-after.png
```

Each run prints how many validation messages it gave. Note the number for the PR.

The before shot needs the editor as it was. The easiest is to take it before you change anything.
Otherwise build `master` in a worktree of its own, and take the shot with that build and the same options:

```bash
git worktree add --detach ../super-editor-before master
cp Super.local.props ../super-editor-before/   # only if you have one
dotnet build ../super-editor-before/src/SuperEditor -c Release --artifacts-path ../super-editor-before/artifacts
../super-editor-before/artifacts/bin/SuperEditor/release/SuperEditor.exe samples/crypt \
  --select door/handle --ticks 30 --size 1600x900 --screenshot shots/handle-before.png
git worktree remove --force ../super-editor-before
```

For something new there is no before shot: use only an after shot, which is labelled "Preview".

For something that moves, use `--record shots/name.mp4 --seconds 3` in place of `--screenshot`.

## 2. Crop them

Crop to the part that changed, with the same numbers for both, so they're the same size and line up. The numbers are width, height, left and top:

```bash
for name in before after; do
  ffmpeg -y -loglevel error -i shots/handle-$name.png -vf crop=600:400:1000:36 shots/handle-$name-crop.png
done
```

Look at every picture. Check that it shows the change, that its label will be true, and that nothing private is in it, such as another project's name or a path in the log.

## 3. Put them in the PR

Repeat `--before`, `--after` and `--label` for more pairs, in the same order.

```bash
PR=123
SHOTS=(--before shots/handle-before-crop.png --after shots/handle-after-crop.png --label "Door handle")
FORMAT=.claude/skills/before-and-after/scripts/format.mjs

gh pr view "$PR" --json body --jq .body > shots/pr-body.md
node $FORMAT --body-file shots/pr-body.md "${SHOTS[@]}" > shots/pr-body-next.md

ATTACH=()
while IFS= read -r file; do ATTACH+=(--attach "$file"); done < <(node $FORMAT --attach-list "${SHOTS[@]}")
gh pr edit "$PR" --body-file shots/pr-body-next.md "${ATTACH[@]}"
```

The script puts the block between `<!-- before-and-after:start -->` and `<!-- before-and-after:end -->`, and replaces the one that's there. It leaves the rest of the description alone.
A new block goes at the end. Before `gh pr edit`, move it up in `shots/pr-body-next.md`, to after the opening lines and before "Tested". Don't split a paragraph, list or table.

`gh` uploads the files and points the description at them.
Read the description again afterwards and check that no `./shots/` is left in it.

## Videos side by side

The steps above put videos under each other, which is usually enough.
For a table, GitHub needs the uploaded addresses first:

1. Upload the videos in a PR comment with `gh pr comment --attach`.
2. Read the comment with `gh api` and take the two `https://github.com/user-attachments/assets/...` addresses.
3. Run the script with `--before-video-url`, `--after-video-url` and `--label` in place of the files, and `gh pr edit` with the result.
4. Check that both addresses are in the description, and only then delete the comment.
