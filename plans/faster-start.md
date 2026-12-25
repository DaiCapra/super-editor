# Faster start: build pipelines in the background, not before the first frame

Steps 1 and 2 are done: Vulkan builds its pipelines on worker threads, merged in `super` as #526. It is in `main` and comes with Super 4.5.0, so the editor has it today only because it builds against the engine's source. The times below were measured before the merge, and a first start hasn't been measured again since.

## What changed since the last measurement
- The 11 to 14 seconds don't reproduce. The unchanged editor now reaches its second loop turn, just after its first frame, in about 2.0 s (5 starts). I don't know what slowed the earlier runs.
- The slow start left is the first one on a machine, or after a shader change, when the driver must compile 86 pipelines. The first cold run took 34 s, 23 s of it pipelines. Later ones, with the shaders' bytes changed to force a compile, took 5.3 s.
- An interface-only game uses 27 of those 86 pipelines.
- So this doesn't make the 3D passes themselves lazy. With pipelines cached, the lights, stages and targets together take only about 0.25 s.

## Prototype, in a scratch copy of the engine (hidden window, 1600x900, 16 threads)
- Cold, as today: 5.3 to 5.5 s to the first frame (3 runs).
- Cold, built on first use: 2.7 to 2.8 s, but each new effect would hitch when it first draws.
- Cold, built on worker threads: 2.3 to 2.4 s, with all 86 done by the first frame. **I recommend this one.**
- Warm: no real difference, about 1.2 to 1.3 s. The screenshots were identical in all three modes.

## Step 1: Vulkan, one PR in `super`
- In `PipelineFactory`, `LivePipeline` starts its build on a worker and returns at once. No pass changes.
- The first bind takes the finished pipeline, waits for it, or builds it itself if no worker has started.
- Leave one core free, so the main thread isn't starved on small machines.
- A failed build throws at first use with the shader's name. Today it throws while loading, so check custom surface shaders still give a clear error.
- `Destroy` and closing skip builds that haven't started and wait for running ones, before layouts, the pipeline cache and the device go.
- Live shader reload waits for a pipeline's first build before replacing it.
- Check that `VulkanValidation` can take messages from several threads.

## Step 2: tests and docs
- GPU tests: a bind before the build is done, closing mid-build, a failing shader, reload mid-build, and an inner game closing while the outer one plays.
- Run the fast suite, the full CI filter, `Rendition.Gpu.Tests` and `dotnet roe`; compare cold and warm starts again.
- Update "The pipeline cache" in `docs/rendering.md`, plus `docs/design/rendition.md` and `gpu-layer.md`.
- The PR presents it as a faster first start for every game and doesn't mention the editor.

## Step 3: separate follow-ups, tried on 2026-12-22
- Done: the editor publishes with ReadyToRun, which takes a start from about 2.7 s to 1.7 s.
- Done, merged as #527: frames with nothing in their world skip the light probes, anti-aliasing and motion blur. About 0.1 s off a start, 220 MB less GPU memory, and much less GPU work.
- Built, not merged: Direct3D 12 builds its pipelines in the background too (`perf/d3d12-background-pipelines`). A first start goes from 4.7 s to 2.4 s. The editor uses Vulkan, so it gains nothing.
- Dropped: removing the second Vulkan check saves about 0.02 s, as the driver then loads later instead.
- Dropped: making the rest of the 3D setup lazy. Without the light probes it's under 0.2 s in all, too little for such a big change.

## Decided
- The engine change was worth it and is merged. What's left is to measure a first start with it, and the Direct3D 12 branch, which the editor doesn't need.
