import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';

describe('API test case coverage', () => {
  it('has a positive and failure case for every endpoint in the API contract', () => {
    const contract = readRepositoryFile('docs/10-api-contract.md');
    const testCases = readRepositoryFile('docs/11-api-test-cases.md');
    const endpoints = extractEndpoints(contract);

    expect(endpoints.length).toBeGreaterThanOrEqual(45);

    const missing = endpoints.filter(
      (endpoint) => !testCases.includes(`\`${endpoint}\``)
    );

    expect(missing, `Missing API test cases:\n${missing.join('\n')}`).toEqual([]);
  });

  it('keeps a non-empty failure column in every API test case row', () => {
    const testCases = readRepositoryFile('docs/11-api-test-cases.md');
    const rows = testCases
      .split(/\r?\n/)
      .filter((line) => line.startsWith('| API-'));

    expect(rows.length).toBeGreaterThanOrEqual(46);

    for (const row of rows) {
      const cells = row
        .split('|')
        .slice(1, -1)
        .map((cell) => cell.trim());

      expect(cells.length, row).toBe(4);
      expect(cells[1], row).toContain('/api/');
      expect(cells[2], row).not.toBe('');
      expect(cells[3], row).not.toBe('');
      expect(cells[3], row).toMatch(/400|401|403|404|405|409|410|413|不得|拒绝/);
    }
  });
});

function readRepositoryFile(relativePath: string): string {
  return readFileSync(resolve(process.cwd(), '..', relativePath), 'utf8');
}

function extractEndpoints(contract: string): string[] {
  const endpoints = new Set<string>();

  for (const line of contract.split(/\r?\n/)) {
    const match = line.match(/^\|\s*([A-Z/]+)\s*\|\s*`?(\/api\/[^`|\s]+)`?\s*\|/);
    if (match === null) {
      continue;
    }

    for (const method of match[1].split('/')) {
      endpoints.add(`${method} ${match[2]}`);
    }
  }

  return [...endpoints].sort();
}
