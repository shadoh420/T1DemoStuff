// Index recordings with the published WebAssembly build under Node, for comparing with the desktop build.
//   node scripts/wasm_index.mjs <publish_dir>/wwwroot/_framework <recordings.txt> <out_dir>
// Output names match scripts/index_baselines.py; compare with `index_baselines.py compare`.
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { join, basename, extname, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const [framework, listing, outDir] = process.argv.slice(2);
const { dotnet } = await import(pathToFileURL(join(resolve(framework), 'dotnet.js')).href);
const runtime = await dotnet.create();
const api = (await runtime.getAssemblyExports(runtime.getConfig().mainAssemblyName)).WasmStudioApi;

mkdirSync(outDir, { recursive: true });
const recs = readFileSync(listing, 'utf8').split(/\r?\n/).map(s => s.trim()).filter(Boolean);
let failed = 0;
recs.forEach((rec, i) => {
  const name = `${String(i + 1).padStart(2, '0')}-${basename(rec, extname(rec)).replace(/[^A-Za-z0-9._-]+/g, '_')}.json`;
  const t = Date.now();
  try {
    const json = api.IndexRecording(readFileSync(rec));
    writeFileSync(join(outDir, name), json);
    console.log(`ok   ${name} ${((Date.now() - t) / 1000).toFixed(1)}s`);
  } catch (e) {
    failed++;
    console.log(`FAIL ${name}: ${e}`);
  }
});
process.exit(failed ? 1 : 0);
