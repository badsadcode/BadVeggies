// Runs inside AvatarLab's page, see drive.mjs. JOB is people.json. Everybody becomes a crowd of one type, so that they share two skeletons and their movements.
const { ARCHETYPE } = await import('/src/core/archetypes.ts'), { exportCrowd } = await import('/src/export/crowd.ts'), { CLIP } = await import('/src/core/clips.ts');
const lab = window.lab;
lab.vp.baker.skinScale = 1;
const rows = [];
for (const [name, who] of Object.entries(JOB.people)) {
  const type = ARCHETYPE[who.type];
  if (!type) throw new Error(`AvatarLab has no character called ${who.type}`);
  ARCHETYPE[name] = { ...type, id: name, label: name, names: name, female: who.sex === 'f' ? 1 : 0, equip: who.holds, ...(who.age ? { age: who.age } : {}) };
  rows.push({ type: name, count: 1 });
}
// Other numbers for some of AvatarLab's movements; its own stay as they are.
for (const [id, numbers] of Object.entries(JOB.changes ?? {})) Object.assign(CLIP[id].base, numbers);
const missing = JOB.clips.filter(c => !CLIP[c]);
if (missing.length) throw new Error(`AvatarLab has no movement called ${missing}`);
const swaps = Object.fromEntries(Object.entries(JOB.people).filter(([, w]) => w.look).map(([n, w]) => [`${n}-0`, w.look]));
const files = await exportCrowd(lab.vp, lab.blk, { name: 'people', seed: JOB.seed, style: 'chunky', rows, women: 'usual', gear: true, sizes: true, swaps },
  { format: 'glb', bones: 'godot', sockets: true, bindPose: 'A', normalY: 'gl', fps: 30, rootMotion: false, speed: 1, grips: false, shapes: false, masks: true, expressions: false, looseTextures: false, textures: 'atlas', textureSize: 512, lods: [0.4, 0.14], godot: false },
  JOB.clips.map(c => CLIP[c]), t => console.log(t));
const b64 = bytes => { let s = ''; for (let i = 0; i < bytes.length; i += 32768) s += String.fromCharCode(...bytes.subarray(i, i + 32768)); return btoa(s); };
// Simple names, and the crowd's list only as far as the game reads it, with the speeds that the feet are made for.
return files.map(f => f.path.endsWith('.crowd.json')
  ? (() => { const c = JSON.parse(new TextDecoder().decode(f.bytes)); return { path: 'people.json', b64: b64(new TextEncoder().encode(JSON.stringify({ clips: JOB.clips.map(id => ({ id, loop: !!CLIP[id].loop, speed: +(CLIP[id].speed ?? 0).toFixed(3) })), people: c.people.map(p => ({ name: p.type, frame: p.frame, held: p.held ?? [] })) }, null, 1))) }; })()
  : { path: f.path.replace(/^(Masks\/)?\d+_(.*?)_01/, '$2').replace('_Mask', '_kinds'), b64: b64(f.bytes) });
