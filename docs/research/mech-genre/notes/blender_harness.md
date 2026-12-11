# Blender harness for LLM-built hard-surface mechs: research report (2026-12-11)

Legend: **[S]** sourced (link), **[M]** measured locally on this machine today, **[I]** my inference. Where evidence is thin I say so.

## 0. Bottom line

- Make **code the source of truth**: a Python package in the repo that builds each chassis headless and exports glTF. Use the MCP session only as a live viewer and probe of that same code. The `.blend` is a throwaway build artefact.
- The connected MCP server (official Blender Lab) is good enough. Nothing else on offer would raise model quality. The quality levers are a helper library, numeric validators, a cheap multi-view render loop, and Philipp's eye on silhouettes.
- Published evidence says agent harnesses and visual self-critique make scripts *run*, but barely make shapes *better*. Budget for that: measure what can be measured, and keep a human in the loop for taste.
- Three local findings matter before starting:
  - The installed Blender is **5.2.2 LTS**, not 5.1 [M].
  - The distro build has **broken colour management** (OCIO config fails to load) [M].
  - The MCP server is v1.0.0; upstream is at v1.0.3 [M].

## 1. MCP servers and harnesses

**What is connected.** The server on this machine is the official Blender Lab one (`blmcp`, v1.0.0, installed from a local checkout dated 1 Aug) [M]. Upstream has tags up to v1.0.3 [M: `git ls-remote https://projects.blender.org/lab/blender_mcp.git`]. I found no changelog, so I can't say what 1.0.1-1.0.3 fix.

**Official Blender Lab MCP** ([repo](https://projects.blender.org/lab/blender_mcp), [docs](https://www.blender.org/lab/mcp-server/); the docs page is behind Cloudflare, so I read the local README instead).
- Deliberately minimal: "does no more than necessary" [S: local `readme.md`].
- Tools: `execute_blender_code`, `execute_blender_code_for_cli` (runs in a background Blender), scene and object summaries, window/area screenshots, `render_viewport_to_path`, `render_thumbnail_to_path`, and search over bundled API and manual RST docs.
- No guard rails: Blender's announcement warns that it executes LLM code without protection ([blender.org](https://www.blender.org/?p=96198), via search snippet only; the page itself is blocked) [S, weak].
- Limits for this job [I]: no multi-view or contact-sheet tool, no mesh-validation tool, and background mode rejects deferred results. All three are things to write yourself anyway.
- The bundled docs are its real advantage. See the API-drift evidence in section 2.

**ahujasid "MCP for Blender"** ([GitHub](https://github.com/ahujasid/blender-mcp), 38k stars) [S].
- Adds a `look` tool (multi-angle views), asset search (Poly Haven, Sketchfab, Poly Pizza), and `generate_3d` through hosted Tripo, Hunyuan, Rodin and Meshy.
- Anonymous telemetry is on by default (`DISABLE_TELEMETRY=true` turns it off). The socket has no authentication.
- For this job its extras are either trivial to script (`look`) or off-target (imported assets conflict with the original-IP rule). Not better for hard-surface work [I].

**Others.**
- `patrykiti/blender-ai-mcp`: many validated atomic tools instead of free code; one directory lists it as archived ([mcpservers.org](https://mcpservers.org/servers/patrykiti/blender-ai-mcp)) [S, weak].
- "Blender MCP Pro" and "3D-Agent": commercial, with vendor claims only; I found no independent test [S, weak: [dev.to](https://dev.to/glglgl/from-blender-mcp-to-3d-agent-the-evolution-of-ai-powered-blender-modeling-1m7d)].
- Atomic-tool servers cap flexibility at whatever tools ship. Free code execution suits frontier models better ([dev.to comparison](https://dev.to/clarkbw--/discrete-mcp-tools-vs-executecode-when-each-wins-1d9c)) [S, opinion piece].

**Skill packs.**
- [MrGipso/blender-cars](https://github.com/MrGipso/blender-cars) is the closest prior art, with the same architecture I recommend: code is the source, the `.blend` is rebuilt from an empty scene, work is split into subsystems, and it has staged runs, control renders, checks (intersections, closed solids) and a 23-item pitfalls list. It came out of a six-week procedural car build. It has 6 stars and shows no quality claims [S]. Worth reading its `references/checks.md` and `pitfalls.md`.
- [arjun988/blender-skills](https://github.com/arjun988/blender-skills) (94 skills, including `hard-surface`): the only review I found never ran it and calls the persona marketing ([thakicloud](https://thakicloud.com/tech-blog/en/agentops/blender-skills-agent/)) [S]. Unproven.

**Reported quality.** Hands-on reports are mostly blogs with commercial interests. They agree that simple hard-surface props built from primitives and booleans come out "reasonably close", while organic or detailed work does not ([3daistudio guide](https://www.3daistudio.com/3d-generator-ai-comparison-alternatives-guide/blender-mcp), [mug log](https://pavankumart18.github.io/ai-blender-design-journey/index2.html), where a boolean failed and curves replaced it) [S, weak]. I found no forum thread showing a good LLM-built mech.

**Verdict.** Keep the official server and update it to 1.0.3. The server choice is not the bottleneck [I].

## 2. Visual feedback loop and what the evidence says

**Published evidence.**
- **3DCodeBench** ([arXiv 2606.01057](https://arxiv.org/html/2606.01057v1); 12 VLMs writing Blender 5.0 scripts, with a human Elo arena) [S]:
  - Traceback retries are the biggest lever: executability rose from 0.702 to 0.974.
  - About 85-90% of failures are **Blender 4.x to 5.0 API drift**.
  - Coding-agent harnesses (Claude Code and others) raised executability from 0.747 to 0.973, but shape quality barely moved (SigLIP-2 change of -0.010).
  - Visual self-critique over four renders gave tiny gains for text-to-3D (+0.003 to +0.0085 SigLIP-2) and was mostly *negative* when reference images were given.
  - More reference views (1 to 4) made no consistent difference.
  - Claude Opus 4.7 had the highest executability but a middling human Elo of 1006; its failure mode was "simplistic floating primitives". The paper names physical plausibility (disconnected parts) as the main bottleneck.
- **LL3M** ([arXiv 2508.08228](https://arxiv.org/html/2508.08228v1)) [S]:
  - Planner, retrieval, coder, critic and verifier agents; five Eevee views framed from the bounding box.
  - Documentation retrieval raised use of complex operations about 5x and cut errors 26%.
  - The critic's value is shown only qualitatively. The VLM missed disconnected handles that one line of user feedback fixed.
  - A user edit took about 38 s, against about 10 min for a regeneration.
- **BlenderGym** ([arXiv 2504.01786](https://arxiv.org/html/2504.01786v1)) [S]:
  - VLM verifiers agree with humans at 0.66, against 0.79 human-to-human and 0.5 for chance.
  - VLMs "hallucinate non-existent visual differences".
  - At small budgets, spend on generating variants; at large budgets, spend on verification.
- **VIGA** ([arXiv 2601.11109](https://arxiv.org/html/2601.11109v2)) [S]:
  - A write-run-render-compare-revise loop with verification tools: canonical bounding-box views, camera moves, zoom, and hiding objects to see occluded parts. It keeps a sliding memory of code and feedback.
  - Large gains over a memory-less baseline (author-reported). There is no ablation that isolates the verifier.
- **MeshCoder** ([arXiv 2508.14879](https://arxiv.org/abs/2508.14879)): a fine-tuned shape-to-code model; not usable as a harness here [S].

**Thin evidence.** I found no study comparing render styles for VLM critique (matcap vs lit, wireframe, silhouette, resolution). Everything in the practice list below is inference, plus local timing.

**What this means in practice [I].**
1. Numeric checks beat looking. Pivots, bounds, attachment, triangle counts and manifoldness should be assertions, because VLM judgment of spatial errors is unreliable.
2. Use renders for style and proportion, and write down a decision each time. An "it looks fine" pass is the trap: the critique loops in the papers accept or hallucinate.
3. Philipp's review of silhouettes and blockouts is the cheapest high-value step. This matches LL3M's timing and his own habit of judging by watching.
4. Give the critique to a fresh-context subagent with only the images, the brief and a checklist. This is not benchmarked for 3D; it follows LL3M's design.

**Render recipe (timed on this machine, RTX 3080, headless) [M].**

| Step | Time |
|---|---|
| Blender startup (`--background --factory-startup`) | 2.1 s |
| Workbench, 512 px, first view | 0.55 s |
| Workbench, 512 px, each further view | 0.04 s |
| EEVEE, first render (shader compile) | 17-21 s |
| EEVEE, each further view | 0.3 s |
| Cycles CPU, 16 samples, 768 px | 3.4 s |
| glTF export of a small part | 0.4 s |

Workbench with matcap, cavity and outline shows 1.5 cm bevels and vent slots clearly at 768 px [M: viewed the render].

Suggested contact sheets [I]:
- **Shape sheet** (every iteration, Workbench matcap + cavity, single colour): front, side, back and top orthographic at a shared scale with a human-height and grid marker, plus two three-quarter perspectives. Tile to roughly 1536x1024.
- **Silhouette sheet**: flat black on white, front and side, at about 128 px per mech, with all six chassis in one row. This is the genre's readability test and the same job as the game's `--lineup`.
- **Topology sheet** (on demand): wireframe overlay and face-orientation colours, to spot flipped normals, sliver triangles and over-dense cylinders.
- **Zoom crops** of named regions (cockpit, a knee, a muzzle cluster). One wide shot hides detail faults; VIGA's zoom and hide tools exist for this reason.
- **Lit EEVEE sheet** only at the material stage, and the **in-engine screenshot** as the final arbiter, since Godot's lighting, tone mapping and scale differ.

## 3. Modelling techniques for scripted hard surface

**What artists do.** The mid-poly workflow is: one- or two-segment bevels on hard edges, **face-weighted normals**, no high-poly bake, tiling materials, and decals for small detail ([Polycount thread](https://polycount.com/discussion/238054/weighted-normals-mid-poly-workflow-clarification), [80.lv mid-poly](https://80.lv/articles/creating-assets-within-the-mid-poly-workflow-in-ue5/); both via search snippets, as Polycount blocks fetching) [S, weak]. HardOps, BoxCutter and MeshMachine automate boolean cutters, bevel management, "plug" details and decals ([80.lv](https://80.lv/articles/tools-and-guides-for-hard-surface-scene-production)) [S]. All of that is reproducible in a script.

**Recommended kit, in order of quality per effort [I unless marked].**
1. **Layered plates over an inner machinery body, with no union booleans.**
   - Build armour as separate closed solids (a convex hull or extruded profile, chamfered, then inset or solidified) that float 2-5 cm over a darker inner frame and simply intersect it.
   - Interpenetrating rigid parts are normal kitbash practice. This gives the layered-armour look, real gaps as panel lines, and avoids most boolean failures.
2. **Profile-driven solids in bmesh.** Extrude 2D polygons (side or top profiles), taper, then run `bmesh.ops.bevel` on *selected* edges for the big silhouette chamfers. Silhouette chamfers are a design decision; micro-bevels are a blanket pass.
3. **Micro-bevel and weighted normals as a standard finish.**
   - Stack: Bevel modifier (angle limit about 30°, 1-2 segments, width 1-2 cm at mech scale), then Triangulate, then Weighted Normal (keep sharp).
   - `Mesh.use_auto_smooth` no longer exists in 5.2 [M]. Use smooth shading plus sharp edges or the Smooth by Angle modifier (present in the bundled manual).
   - Custom normals export through glTF `NORMAL` [M: exported a test part].
4. **Booleans only where depth shows** (vents, bores, recessed cockpits, muzzle holes).
   - 5.2 has `FLOAT`, `EXACT` and `MANIFOLD` solvers [M]. "FAST" was renamed "FLOAT" in 5.0 ([release notes](https://developer.blender.org/docs/release_notes/5.0/python_api/)) [S].
   - On a test part (8 cutters) the solvers took 38 ms, 6 ms and 7 ms, and all gave manifold output [M].
   - A micro-bevel after the boolean left 7-10 zero-area faces and 9-22 n-gons, even on that trivial part [M]. Run a cleanup after applying: merge by distance, dissolve degenerate, triangulate.
5. **Round machinery from revolve profiles** (joint drums, barrels, pistons): `bmesh.ops.spin` or cones with deliberate segment counts (12, 16 or 24 by size). Pistons are two cylinders plus an aim helper; hoses are curves with a bevel, or the new **Curve to Tube** modifier in 5.0 ([modeling notes](https://developer.blender.org/docs/release_notes/5.0/modeling/)) [S].
6. **A greeble library in code.** Functions returning meshes: bolt ring, vent grille, missile tube grid (N x M), muzzle cluster, handrail, antenna, hydraulic piston, heat-sink fins, hatch. Place them with shared mesh data, which exports as one glTF mesh referenced by many nodes.
7. **Mirror by construction.** Build the left side and mirror in code. Keep some asymmetry (an antenna, a different arm weapon) as a deliberate parameter.

**Avoid or defer [I].**
- Subdivision surfaces: wrong for mid-poly, and they need support loops.
- SDF, metaball or voxel-remesh modelling: gives soft, dense, uncontrolled topology; fine only for a blockout.
- Hand-built Geometry Nodes trees from Python: verbose, hard for an agent to inspect, and the modifier-input API changed in 5.2 (`modifier["id"]` became `modifier.properties.inputs.id.value`, [5.2 notes](https://developer.blender.org/docs/release_notes/5.2/python_api/)) [S]. Using the built-in GN-based modifiers (Array, Curve to Tube) is fine.
- Shrinkwrapped plates: only worth it on curved hulls, which this look mostly lacks.
- Boolean-cut panel-line grooves: fragile and costly in triangles. Prefer real plate gaps or decals.

**What reliably breaks when scripted.**
- `bpy.ops` calls that depend on context or mode. Prefer `bmesh` and the data API [S: the MCP server's own instructions; I].
- Bevel width larger than adjacent faces, which gives overlaps and spikes. Clamp it and check [I].
- Booleans on coplanar faces or non-manifold cutters. Offset cutters by an epsilon and keep them closed [I].
- Bevel after boolean leaving slivers [M].
- Floating or disconnected parts: the top failure mode in 3DCodeBench [S].
- Objects with un-applied scale, which distort bevel widths [I].
- Cutter objects leaking into the export. In my test they were exported until excluded [M].

**CAD alternative.** LLMs write CadQuery well ([Text-to-CadQuery](https://arxiv.org/html/2505.06507v1)) [S], and a FreeCAD MCP is connected. CAD kernels give exact chamfers, but tessellation gives no control over UVs or vertex colours, fillets fail in their own ways, and it adds a second toolchain. Not recommended as the main path [I].

## 4. Materials and export to Godot

**What Godot's glTF importer handles.** A grep of `modules/gltf/gltf_document.cpp` on master [M/S: [source](https://github.com/godotengine/godot/blob/master/modules/gltf/gltf_document.cpp)] shows these extensions: `KHR_texture_transform`, `KHR_materials_emissive_strength`, `KHR_materials_unlit`, `KHR_materials_pbrSpecularGlossiness`, `KHR_lights_punctual`, `KHR_node_visibility`, `KHR_animation_pointer` and `GODOT_single_root`.
- **Not present:** `EXT_mesh_gpu_instancing`, clearcoat, sheen, specular, anisotropy, transmission. Leave Blender's "GPU Instances" export option off and keep to core metal/rough.
- **Extras:** glTF `extras` on nodes, meshes and materials become `get_meta("extras")` (source lines 80-93, 596, 1420) [S]. Blender empties with custom properties export as nodes carrying extras [M]. Use them for mount points and muzzle markers.
- **Name suffixes** (`-col`, `-noimp` and others) are documented in [Godot's docs](https://docs.godotengine.org/en/stable/tutorials/assets_pipeline/importing_3d_scenes/node_type_customization.html) [S].

**What Blender's exporter writes** [S: bundled manual `scene_gltf2.rst`].
- Only what it recognises around a Principled BSDF: base colour, metallic/roughness, normal map, emissive, and occlusion through the `glTF Material Output` group. Occlusion, roughness and metallic can share one ORM image.
- **Procedural shader nodes do not export**; they must be baked to images.
- Quads and n-gons are triangulated on export.
- Vertex colour has `Material`, `Active` and `Name` modes. Other attributes export only if their name starts with an underscore; one forum user reports Godot does not import those ([forum](https://forum.godotengine.org/t/blender-vertex-paint-to-godot/133830)) [S, weak].
- Enable backface culling on the Blender material, or Godot sets cull mode to disabled ([Godot docs](https://docs.godotengine.org/en/stable/tutorials/assets_pipeline/importing_3d_scenes/available_formats.html)) [S].

**Godot material facts** [S: [StandardMaterial3D docs](https://docs.godotengine.org/en/stable/tutorials/3d/standard_material_3d.html)].
- ORM textures are supported.
- Normal maps are OpenGL-style and use the red and green channels only.
- Vertex colour is ignored unless "Use as Albedo" is set.
- Detail textures have a mask; triplanar mapping works in object or world space.
- Decal nodes are clustered in Forward+ and exclude objects by layer cull mask ([decals docs](https://docs.godotengine.org/en/4.7/tutorials/3d/using_decals.html)) [S].

**Recommended material strategy [I].**
- **Phase 1: no unique textures.**
  - Bevels plus weighted normals carry the shading.
  - Export `COLOR_0` as mask channels computed in the build script: R for the paint or faction-tint region, G for edge wear from the dihedral angle at each vertex (deterministic, no Cycles needed), B for cavity or AO, A spare.
  - One shared Godot `ShaderMaterial` does triplanar tiling detail (paint, bare metal, a grunge roughness map), tints by mask, and wears edges by G.
  - Export materials as named slots (`armor`, `frame`, `glow`, `glass`) and bind Godot materials by slot name in the C# loader.
  - Cost: one shader, zero UV work, and it scales to all six chassis.
- **Phase 2, if it looks flat.** Smart UV Project, then a headless Cycles bake of AO (and a Bevel-node normal if wanted) to one ORM atlas per chassis. Baking pointiness has known artefacts ([issue 97641](https://projects.blender.org/blender/blender/issues/97641)) [S], and Blender has no curvature bake pass ([StraySpark](https://www.strayspark.studio/blog/curvature-maps-blender-substance-painter-alternative)) [S, weak].
- **Decals** (numbers, hazard stripes, unit marks): mesh decals from a small atlas, as floating quads with alpha, or Godot Decal nodes parented to joints.
- **Trim sheets** only if phase 1 and 2 are both insufficient. They need a UV discipline that is hard to verify by script.

**Import settings.** Start with **Generate LODs off**. Several users report shading damage from the importer's normal-welding simplifier ([forum](https://forum.godotengine.org/t/weird-triangle-shadow-artifacts-on-my-model/113580), [godot#76436](https://github.com/godotengine/godot/issues/76436)) [S, weak; not confirmed for custom-normal meshes]. Skip tangents until normal maps exist.

## 5. Generative 3D and concept images

- **TRELLIS.2** ([GitHub](https://github.com/microsoft/TRELLIS.2)): MIT for code and weights. The README requires an NVIDIA GPU with **at least 24 GB**, tested on A100/H100 [S]. It does not fit the 10 GB RTX 3080 here [M]. I found no credible low-VRAM fork.
- **Hunyuan3D-2.1** ([GitHub](https://github.com/Tencent-Hunyuan/Hunyuan3D-2.1)): open weights; about 10 GB for shape, 21 GB for texture, 29 GB for both [S]. Shape-only is borderline on this card. A secondary source says 2mini runs shape-only in 6 GB ([DeepWiki](https://deepwiki.com/Tencent/Hunyuan3D-2/2.1-installation)) [S, weak]. The Tencent community licence reportedly excludes the EU, UK and South Korea ([trellis2.app blog](https://trellis2.app/blog/trellis-2-vs-hunyuan-3d)) [S, weak; read the licence text before use].
- **Hunyuan 3.x, Tripo 3.5, Meshy 6, Rodin Gen-2.5** are hosted or API-only as far as I could find [S, weak].
- **Quality on mechs.** A vendor comparison shows the newest models now form real vent slats and crisp bolts, but as one fused mesh of **2-5 million triangles**, with up to 324 open edges and no part separation ([3daistudio, Dec 2026](https://www.3daistudio.com/blog/tripo-3-5-vs-tripo-3-1-vs-hunyuan-3-6)) [S, vendor]. Other rankings are also vendor-authored ([Hackernoon, by a Meshy employee](https://hackernoon.com/how-i-stress-tested-3-ai-3d-generators-on-the-same-inputs-what-the-numbers-actually-show)). There is no independent hard-surface verdict.
- **Is a hybrid sensible?** Only as a reference [I]. A fused, dense mesh cannot provide joint-pivoted rigid parts at fixed leg lengths, so everything would be rebuilt anyway. A generated mesh could be an underlay for proportion study, but a 2D sheet does most of that job. 3DCodeBench found extra reference views gave no gain, and photo intermediates hurt some models [S].
- **IP risk.** These generators tend to reproduce recognisable franchise mechs, which the project's original-IP rule forbids [I].
- **Concept images.** Use Philipp's own references and the proportion principles in `docs/research/mech-genre/notes/visual_design_language.md`. He rejected gimmick-themed proposals before. Feed the agent orthographic front and side sketches plus written proportion ratios, not mood paintings [I].

## 6. Harness details

- **Headless run:** `blender --background --factory-startup --python-exit-code 1 --python tools/build.py -- --chassis X`. About 2 s startup plus well under 1 s per part at this complexity [M]. A full build, check and shape-sheet loop should take about 5-10 s per chassis [I]. `gpu.init()` was added in 5.2 for GPU use in background mode ([5.2 notes](https://developer.blender.org/docs/release_notes/5.2/python_api/)) [S]. Workbench and EEVEE rendered headless here without it [M].
- **Local Blender problem [M]:** `/usr/bin/blender` (distro build, 5.2.2 LTS) logs `OpenColorIO Error ... config is version 2.5 ... library (2.4.2) is not able to load`, and `view_transform` offers only `NONE`. Lit renders and bakes will not match a normal install. **Use the official blender.org 5.2 LTS tarball and pin its path.** LTS releases get no API changes ([policy, secondary source](https://app.cinevva.com/guides/blender-5-for-game-artists)) [S, weak].
- **`bpy` from PyPI:** latest is 5.3.1 and needs Python 3.13 exactly; system Python is 3.14.8 [M: PyPI JSON]. It would need a uv-managed 3.13 environment and would be a different version from the GUI Blender. Use the binary. Keep geometry maths free of `bpy` where possible so plain pytest can cover it.
- **Determinism [I, verify]:** build from an empty factory scene, seed any RNG, avoid operators, and apply modifiers in a fixed order. Record a manifest per part (vertex and triangle counts, bounds, a hash of rounded positions) and fail when it changes unexpectedly. I did not test whether the exact boolean solver gives identical output across runs.
- **Model unit tests [I]:**
  - Each part's origin equals the rig joint within 1 mm.
  - Bone-axis length equals the gameplay `L1`/`L2`/`L3`.
  - Visual bounds relate sensibly to the hit volumes: cover them, with limited overhang.
  - Mount empties exist with the right names and extras.
  - Per-part and per-mech triangle budgets hold.
  - No zero-area faces, no n-gons after triangulation, no flipped normals, no loose vertices.
  - Every sub-shape overlaps its parent (the anti-floating check).
  - Scale is applied; the left side mirrors the right except where flagged.
  - Feet reach the ground plane at rest pose.
  - A swept-joint check confirms parts don't collide across the IK range.
- **5.x API changes that break old scripts** [S: [5.0](https://developer.blender.org/docs/release_notes/5.0/python_api/), [5.1](https://developer.blender.org/docs/release_notes/5.1/python_api/), [5.2](https://developer.blender.org/docs/release_notes/5.2/python_api/)]:
  - EEVEE's identifier is `BLENDER_EEVEE` again (was `BLENDER_EEVEE_NEXT`).
  - Boolean solver `FAST` is now `FLOAT`.
  - `scene.node_tree` is removed in favour of `scene.compositing_node_group`; the File Output node API changed.
  - Dict-style access to `bpy.props` data (`scene['cycles']`) is removed.
  - `bgl` is removed.
  - `ImageFormatSettings.media_type` must be set before `file_format`.
  - Render pass names changed.
  - UV selection attributes changed.
  - Python is 3.13 from 5.1.
  - Geometry Nodes modifier inputs moved to `modifier.properties.inputs` in 5.2.
  - `use_auto_smooth` is gone (confirmed absent [M]).
  - Given that API drift caused 85-90% of failures in 3DCodeBench, grep the bundled docs before using any API from memory.

## 7. Recommended setup

**Single source of truth for dimensions.** A small `dotnet` exporter (test or CLI) dumps each chassis to `art/spec/<chassis>.json`: the joint tree with rest positions (the hierarchy built in `MechRig.Build`), `L1`/`L2`/`L3`, hip width, hit spheres, mount anchors, scale. The Blender build reads that file. The validators compare the exported glTF against it. No dimension is typed twice.

**Layout (suggestion).**
```
art/
  spec/                 generated JSON per chassis (from C#)
  mechkit/              helper library: pure Python + bmesh
    prims.py            profile extrude, chamfer box, revolve, plate (inset/solidify)
    finish.py           micro-bevel + triangulate + weighted normals, cleanup, vertex-colour masks
    greebles.py         vents, bolts, tube grids, muzzle clusters, pistons, hoses
    rig.py              load spec, create joint empties, attach/mirror, mount markers
    validate.py         all checks, returns a JSON report
    review.py           contact sheets (shape, silhouette, topology, zoom)
    export.py           glTF settings in one place
  chassis/<name>.py     one design per file, parameters at the top
  build.py              CLI: build, validate, review, export; non-zero exit on failure
  out/                  .blend and review PNGs (gitignored)
assets/mechs/<name>.glb exported models (committed)
```

**The loop.**
1. **Reference:** Philipp's images, plus a written proportion sheet (ratios, what the silhouette emphasises).
2. **Blockout:** boxes and drums only, on the true joints. Silhouette sheet with all six chassis in a row. **Philipp approves here.**
3. **In-engine check, early:** export the blockout and run `--lineup` and `--parade`. Motion exposes clipping and bad proportions that a still cannot.
4. **Primary forms:** silhouette chamfers and plate layering. Shape sheet, fresh-context critic subagent, numeric validation.
5. **Secondary detail:** greebles, vents, weapons, pistons. Zoom crops.
6. **Materials:** masks and the shared shader; lit sheet; in-engine screenshots under game lighting.
7. **Commit** the script and the `.glb` together, with the validation report and a manifest diff.

**Interactive MCP use.** In the live Blender, `importlib.reload` the same `mechkit` and run `chassis.<name>.build()`, so Philipp can orbit and comment. Never hand-edit the live scene into a state the script cannot reproduce.

**Write first:** `rig.py` (spec, joints, attach), `finish.py`, `validate.py`, `review.py`, then `prims.py`. Add greebles only once one blockout is approved.

**Top risks.**
1. **Taste, not tooling.** The benchmarks show runnable but "simplistic primitive" output from this model family, and box mechs were already judged crude. Mitigate with reference-driven proportions, a silhouette gate with Philipp, and a deep greeble library.
2. **VLM self-review is weak** (0.66 verifier agreement, hallucinated differences). Mitigate with numeric checks, zoom crops, a fresh-context critic and a human gate.
3. **Rig mismatch.** Parts that look right in a rest pose can clip in motion. Mitigate with the swept-joint check and early `--parade` captures.
4. **Flat materials.** With no unique textures the mechs may read as plastic. Phase 2 baking is the fallback; budget for it.
5. **Environment drift.** Broken distro colour management and API changes between versions. Pin an official LTS build.
6. **Bevel and boolean slivers** at small scale. The cleanup pass and zero-area test must be mandatory.
7. **Scope.** Six chassis times detail. Finish one chassis end-to-end, including in-engine, before starting the second.

---
Local experiment scripts and renders: `/tmp/claude-1000/s/821011099646/scratchpad/exp/` (`t1.py`, `t2.py`, `r_BLENDER_WORKBENCH.png`, `r_BLENDER_EEVEE.png`). No files outside the scratchpad were modified.
