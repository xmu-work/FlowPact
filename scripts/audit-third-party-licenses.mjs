import { existsSync, readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { homedir } from 'node:os';
import { join, resolve } from 'node:path';

const root = resolve(import.meta.dirname, '..');
const packageCache = join(homedir(), '.nuget', 'packages');

function findFiles(directory, fileName, output = []) {
  if (!existsSync(directory)) return output;
  for (const entry of readdirSync(directory, { withFileTypes: true })) {
    const path = join(directory, entry.name);
    if (entry.isDirectory()) {
      if (!['bin', 'node_modules', 'dist', '.git'].includes(entry.name)) {
        findFiles(path, fileName, output);
      }
    } else if (entry.name === fileName) {
      output.push(path);
    }
  }
  return output;
}

const nuget = new Map();
for (const assetsPath of findFiles(join(root, 'backend'), 'project.assets.json')) {
  const assets = JSON.parse(readFileSync(assetsPath, 'utf8'));
  for (const [library, metadata] of Object.entries(assets.libraries ?? {})) {
    if (metadata.type !== 'package') continue;
    const separator = library.lastIndexOf('/');
    const id = library.slice(0, separator);
    const version = library.slice(separator + 1);
    const key = `${id}@${version}`;
    if (nuget.has(key)) continue;
    const nuspec = join(
      packageCache,
      id.toLowerCase(),
      version,
      `${id.toLowerCase()}.nuspec`
    );
    let license = 'UNRESOLVED';
    let licenseUrl = null;
    if (existsSync(nuspec)) {
      const xml = readFileSync(nuspec, 'utf8');
      license =
        xml.match(/<license[^>]*>([^<]+)<\/license>/i)?.[1]?.trim() ??
        xml.match(/<licenseUrl>([^<]+)<\/licenseUrl>/i)?.[1]?.trim() ??
        'UNRESOLVED';
      licenseUrl =
        xml.match(/<licenseUrl>([^<]+)<\/licenseUrl>/i)?.[1]?.trim() ?? null;
    }
    nuget.set(key, {
      id,
      version,
      license: normalizeLicense(license),
      licenseUrl
    });
  }
}

function normalizeLicense(value) {
  if (value.includes('K4os')) return 'MIT';
  if (value.includes('xunit/xunit')) return 'Apache-2.0';
  return value;
}

const packageLock = JSON.parse(
  readFileSync(join(root, 'frontend', 'package-lock.json'), 'utf8')
);
const npmCounts = {};
for (const [path, pkg] of Object.entries(packageLock.packages ?? {})) {
  if (!path) continue;
  const license = pkg.license ?? 'UNRESOLVED';
  npmCounts[license] = (npmCounts[license] ?? 0) + 1;
}

const report = {
  nugetPackages: [...nuget.values()].sort((left, right) =>
    left.id.localeCompare(right.id) || left.version.localeCompare(right.version)
  ),
  nugetLicenseSummary: Object.fromEntries(
    [...new Set([...nuget.values()].map((item) => item.license))]
      .sort()
      .map((license) => [
        license,
        [...nuget.values()].filter((item) => item.license === license).length
      ])
  ),
  npmLicenseSummary: Object.fromEntries(
    Object.entries(npmCounts).sort(([left], [right]) => left.localeCompare(right))
  ),
  unresolved: [
    ...nuget.values()
      .filter((item) => item.license === 'UNRESOLVED')
      .map((item) => `NuGet:${item.id}@${item.version}`),
    ...(npmCounts.UNRESOLVED
      ? [`npm:${npmCounts.UNRESOLVED} packages`]
      : [])
  ]
};

const outputPath = join(
  root,
  'docs',
  'evidence',
  'third-party-license-audit.json'
);
writeFileSync(outputPath, `${JSON.stringify(report, null, 2)}\n`, 'utf8');
console.log(JSON.stringify(report.nugetLicenseSummary, null, 2));
console.log(JSON.stringify(report.npmLicenseSummary, null, 2));
if (report.unresolved.length > 0) {
  console.error(`Unresolved licenses: ${report.unresolved.join(', ')}`);
  process.exitCode = 1;
}
