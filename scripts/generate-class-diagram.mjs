import { mkdir, writeFile } from 'node:fs/promises';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

import { chromium } from '../frontend/node_modules/playwright/index.mjs';

const root = resolve(import.meta.dirname, '..');
const outputDirectory = resolve(root, 'docs', 'diagrams');
const diagrams = [
  {
    name: 'class-diagram',
    title: 'FlowPact 核心图文档类图（DiagramService 居中）',
    width: 1800,
    height: 1380,
    boxes: [
      box('user', 'User', 40, 60, 260, 160, ['- id: Guid', '- username: string', '- status: UserStatus'], ['+ Disable(now)', '+ Activate(now)', '+ ChangePassword(hash, now)']),
      box('folder', 'Folder', 340, 60, 220, 150, ['- id: Guid', '- ownerId: Guid', '- name: string'], ['+ Rename(name, now)']),
      box('diagram', 'Diagram', 650, 60, 300, 170, ['- id: Guid', '- ownerId: Guid', '- folderId: Guid?', '- currentVersionNo: int'], ['+ MoveToRecycleBin(now, ttl)', '+ Restore(now)', '+ TransferOwnership(id, now)']),
      box('content', 'DiagramContent', 1050, 60, 260, 150, ['- diagramId: Guid', '- xml: string', '- sizeBytes: int'], ['+ Replace(xml, size, now)']),
      box('version', 'DiagramVersion', 1400, 60, 320, 160, ['- diagramId: Guid', '- versionNo: int', '- xml: string', '- sourceVersionNo: int?'], ['immutable snapshot']),
      interfaceBox('folderRepo', 'IFolderRepository', 180, 360, 300, 160, ['+ BelongsToAsync(...)', '+ MoveDiagramsToRootAsync(...)']),
      interfaceBox('diagramRepo', 'IDiagramRepository', 700, 360, 340, 180, ['+ GetActiveAccessAsync(...)', '+ TryAdvanceVersionAsync(...)', '+ ListAsync(...)']),
      interfaceBox('unitOfWork', 'IUnitOfWork', 1160, 360, 280, 150, ['+ BeginTransactionAsync()', '+ SaveChangesAsync()']),
      box('service', 'DiagramService', 680, 620, 440, 260, ['- _diagrams: IDiagramRepository', '- _folders: IFolderRepository', '- _unitOfWork: IUnitOfWork'], ['+ CreateAsync(user, command)', '+ ImportAsync(user, file)', '+ GetContentAsync(user, id)', '+ ExportRawAsync(user, id)', '+ SaveContentAsync(user, command)']),
      box('guard', 'DiagramAccessGuard', 200, 660, 300, 180, ['«static»', '+ RequireReadAsync(...)', '+ RequireEditAsync(...)', '+ RequireOwnerAsync(...)']),
      box('limits', 'DiagramLimits', 1240, 660, 260, 130, ['+ MaxContentBytes: int'], ['record']),
      box('audit', 'AuditLogWriter', 1280, 860, 320, 150, ['- _dbContext', '- _clock'], ['+ Add(actor, action, object, detail)']),
      box('diagramAdapter', 'DiagramRepository', 700, 1060, 340, 190, ['«implements»', '- _dbContext'], ['+ GetActiveAccessAsync(...)', '+ TryAdvanceVersionAsync(...)', '+ PruneVersionsAsync(...)']),
      box('folderAdapter', 'FolderRepository', 180, 1060, 300, 180, ['«implements»', '- _dbContext'], ['+ NameExistsAsync(...)', '+ MoveDiagramsToRootAsync(...)']),
      box('uowAdapter', 'EfUnitOfWork', 1160, 1060, 280, 170, ['«implements»', '- _dbContext'], ['+ BeginTransactionAsync()', '+ SaveChangesAsync()'])
    ],
    edges: [
      association('user', 'diagram', [[170, 220], [170, 310], [800, 310], [800, 230]], '所有者 1 / 0..*', 470, 302),
      association('folder', 'diagram', [[560, 140], [650, 140]], '0..1 / 0..*', 590, 130),
      association('diagram', 'content', [[950, 140], [1050, 140]], '1 / 1', 980, 130),
      association('diagram', 'version', [[800, 230], [800, 275], [1560, 275], [1560, 220]], '1 / 0..*', 1120, 267),
      dependency('service', 'diagramRepo', [[800, 620], [800, 540]]),
      dependency('service', 'folderRepo', [[680, 720], [535, 720], [535, 520], [480, 520]]),
      dependency('service', 'unitOfWork', [[1060, 620], [1060, 575], [1300, 575], [1300, 510]]),
      dependency('service', 'guard', [[680, 750], [500, 750]]),
      dependency('service', 'limits', [[1120, 750], [1240, 750]]),
      realization('diagramAdapter', 'diagramRepo', [[700, 1100], [580, 1100], [580, 575], [820, 575], [820, 540]]),
      realization('folderAdapter', 'folderRepo', [[220, 1100], [105, 1100], [105, 440], [180, 440]]),
      realization('uowAdapter', 'unitOfWork', [[1440, 1100], [1600, 1100], [1600, 590], [1350, 590], [1350, 510]])
    ]
  },
  {
    name: 'class-diagram-sharing',
    title: 'FlowPact 分享协作类图（SharingService 居中）',
    width: 1740,
    height: 1180,
    boxes: [
      box('user', 'User', 80, 60, 260, 160, ['- id: Guid', '- username: string', '- status: UserStatus'], ['+ Disable(now)']),
      box('diagram', 'Diagram', 620, 60, 320, 170, ['- id: Guid', '- ownerId: Guid', '- folderId', '- currentVersionNo'], ['+ TransferOwnership(id, now)']),
      box('collab', 'DiagramCollaborator', 1110, 60, 300, 160, ['- diagramId: Guid', '- userId: Guid', '- permission'], ['+ ChangePermission(...)']),
      box('share', 'ShareLink', 1110, 250, 300, 180, ['- tokenHash: string', '- expiresAt: DateTime?', '- revokedAt: DateTime?', '- accessCount: long'], ['+ IsActive(now)', '+ Revoke(now)', '+ RegisterAccess()']),
      interfaceBox('sharingRepo', 'ISharingRepository', 120, 480, 310, 160, ['+ RegisterShareAccessAsync(...)', '+ AddCollaboratorAsync(...)']),
      interfaceBox('diagramRepo', 'IDiagramRepository', 600, 480, 320, 160, ['+ GetActiveAccessAsync(...)', '+ LockActiveForUpdateAsync(...)']),
      interfaceBox('unitOfWork', 'IUnitOfWork', 990, 480, 250, 150, ['+ BeginTransactionAsync()', '+ SaveChangesAsync()']),
      interfaceBox('tokens', 'ISecretTokenService', 1300, 480, 300, 150, ['+ Generate()', '+ Hash(token)']),
      box('service', 'SharingService', 590, 740, 520, 260, ['- _diagrams: IDiagramRepository', '- _sharing: ISharingRepository', '- _tokens: ISecretTokenService', '- _unitOfWork'], ['+ CreateShareLinkAsync(...)', '+ GetSharedDiagramAsync(token)', '+ AddCollaboratorAsync(...)', '+ TransferOwnershipAsync(...)']),
      box('accessGuard', 'DiagramAccessGuard', 110, 790, 300, 170, ['«static»', '+ RequireReadAsync(...)', '+ RequireEditAsync(...)', '+ RequireOwnerAsync(...)']),
      box('audit', 'IAuditLogWriter', 1220, 790, 310, 150, ['«interface»', '+ Add(actor, action, object, detail)'])
    ],
    edges: [
      association('user', 'diagram', [[340, 140], [620, 140]], '所有者 1 / 0..*', 470, 130),
      association('diagram', 'collab', [[940, 140], [1110, 140]], '1 / 0..*', 985, 130),
      association('diagram', 'share', [[860, 230], [860, 280], [1110, 280]], '1 / 0..*', 985, 272),
      association('user', 'collab', [[340, 180], [480, 180], [480, 452], [1500, 452], [1500, 140], [1410, 140]], '0..* / 0..*', 780, 444),
      dependency('service', 'sharingRepo', [[650, 740], [650, 690], [275, 690], [275, 640]]),
      dependency('service', 'diagramRepo', [[760, 740], [760, 640]]),
      dependency('service', 'unitOfWork', [[950, 740], [950, 630]]),
      dependency('service', 'tokens', [[1050, 740], [1050, 700], [1450, 700], [1450, 630]]),
      dependency('service', 'accessGuard', [[590, 870], [410, 870]]),
      dependency('service', 'audit', [[1110, 870], [1220, 870]])
    ]
  },
  {
    name: 'class-diagram-administration',
    title: 'FlowPact 管理审计类图（AdministrationService 居中）',
    width: 2220,
    height: 1080,
    boxes: [
      box('permission', 'Permission', 40, 60, 250, 150, ['- code: string', '- description: string'], ['seed-only']),
      box('rolePermission', 'RolePermission', 350, 60, 270, 150, ['- roleCode: string', '- permissionCode: string'], ['composite key']),
      box('role', 'Role', 680, 60, 240, 150, ['- code: string', '- name: string'], ['+ Permissions']),
      box('userRole', 'UserRole', 980, 60, 250, 150, ['- userId: Guid', '- roleCode: string'], ['+ ChangeRole(code)']),
      box('user', 'User', 1290, 60, 270, 160, ['- id: Guid', '- username: string', '- status: UserStatus'], ['+ Disable(now)', '+ Activate(now)']),
      box('session', 'UserSession', 1620, 60, 260, 160, ['- tokenHash: string', '- expiresAt', '- revokedAt'], ['+ Revoke(now)']),
      box('auditLog', 'AuditLog', 1940, 60, 240, 160, ['- actorUserId: Guid?', '- action: string', '- detail: string?'], ['immutable record']),
      interfaceBox('adminRepo', 'IAdminRepository', 120, 360, 300, 160, ['+ ListUsersAsync(...)', '+ ListRolesAsync(...)', '+ ListAuditLogsAsync(...)']),
      interfaceBox('sessionRepo', 'ISessionRepository', 500, 360, 300, 160, ['+ RevokeOtherSessionsAsync(...)', '+ RevokeAllSessionsAsync(...)']),
      interfaceBox('hasher', 'IPasswordHasher', 880, 360, 260, 150, ['+ Hash(password)', '+ Verify(password, hash)']),
      interfaceBox('unitOfWork', 'IUnitOfWork', 1220, 360, 250, 150, ['+ BeginTransactionAsync()', '+ SaveChangesAsync()']),
      interfaceBox('clock', 'IClock', 1550, 360, 210, 130, ['+ UtcNow']),
      interfaceBox('auditWriter', 'IAuditLogWriter', 1840, 360, 330, 150, ['+ Add(actor, action, object, detail)']),
      box('service', 'AdministrationService', 760, 650, 620, 280, ['- _admin: IAdminRepository', '- _sessions: ISessionRepository', '- _passwordHasher', '- _unitOfWork', '- _clock: IClock', '- _auditLogs: IAuditLogWriter'], ['+ CreateUserAsync(...)', '+ UpdateUserStatusAsync(...)', '+ UpdateRolePermissionsAsync(...)', '+ AssignRoleAsync(...)', '+ ListAuditLogsAsync(...)', '+ ListAdminDiagramsAsync(...)']),
      box('policy', 'PasswordPolicy', 250, 700, 280, 150, ['«static»', '+ MinimumLength = 8', '+ MaximumLength = 128'], ['+ Validate(password)']),
      box('flowAuth', 'AuthenticationService', 1570, 700, 360, 210, ['- _users', '- _sessions', '- _passwordHasher'], ['+ LoginAsync(...)', '+ ChangePasswordAsync(...)', '+ LogoutAsync(...)'])
    ],
    edges: [
      association('permission', 'rolePermission', [[290, 135], [350, 135]], '1 / 0..*', 305, 125),
      association('rolePermission', 'role', [[620, 135], [680, 135]], '0..* / 1', 635, 125),
      association('role', 'userRole', [[920, 135], [980, 135]], '1 / 0..*', 935, 125),
      association('userRole', 'user', [[1230, 135], [1290, 135]], '0..* / 1', 1245, 125),
      association('user', 'session', [[1560, 135], [1620, 135]], '1 / 0..*', 1575, 125),
      association('user', 'auditLog', [[1560, 190], [1560, 250], [2060, 250], [2060, 220]], 'actor 0..1', 1750, 242),
      dependency('service', 'adminRepo', [[860, 650], [860, 570], [270, 570], [270, 520]]),
      dependency('service', 'sessionRepo', [[930, 650], [930, 585], [650, 585], [650, 520]]),
      dependency('service', 'hasher', [[1050, 650], [1050, 510]]),
      dependency('service', 'unitOfWork', [[1230, 650], [1230, 585], [1345, 585], [1345, 510]]),
      dependency('service', 'clock', [[1300, 650], [1300, 620], [1655, 620], [1655, 490]]),
      dependency('service', 'auditWriter', [[1300, 650], [1300, 600], [2005, 600], [2005, 510]]),
      dependency('policy', 'service', [[530, 760], [760, 760]]),
      dependency('flowAuth', 'sessionRepo', [[1660, 700], [1660, 615], [720, 615], [720, 520]]),
      dependency('flowAuth', 'hasher', [[1640, 700], [1640, 570], [1000, 570], [1000, 510]])
    ]
  }
];

function box(id, title, x, y, width, height, attributes = [], methods = [], stereotype = null) {
  return { id, title, x, y, width, height, attributes, methods, stereotype, interface: false };
}

function interfaceBox(id, title, x, y, width, height, methods = []) {
  return {
    id,
    title,
    x,
    y,
    width,
    height,
    attributes: [],
    methods,
    stereotype: '«interface»',
    interface: true
  };
}

function association(from, to, points, label, labelX, labelY) {
  return { from, to, points, kind: 'association', label, labelX, labelY };
}

function dependency(from, to, points) {
  return { from, to, points, kind: 'dependency' };
}

function realization(from, to, points) {
  return { from, to, points, kind: 'realization' };
}

function assertNoOverlap(boxes, diagramName) {
  for (let left = 0; left < boxes.length; left += 1) {
    for (let right = left + 1; right < boxes.length; right += 1) {
      const a = boxes[left];
      const b = boxes[right];
      const overlaps =
        a.x < b.x + b.width &&
        a.x + a.width > b.x &&
        a.y < b.y + b.height &&
        a.y + a.height > b.y;
      if (overlaps) {
        throw new Error(`${diagramName}: 类框重叠 ${a.title} / ${b.title}`);
      }
    }
  }
}

function assertEdgesClear(boxes, edges, diagramName) {
  const byId = new Map(boxes.map((item) => [item.id, item]));
  for (const edge of edges) {
    const from = byId.get(edge.from);
    const to = byId.get(edge.to);
    for (let index = 0; index < edge.points.length - 1; index += 1) {
      const [x1, y1] = edge.points[index];
      const [x2, y2] = edge.points[index + 1];
      for (let step = 0; step <= 100; step += 1) {
        const x = x1 + ((x2 - x1) * step) / 100;
        const y = y1 + ((y2 - y1) * step) / 100;
        for (const candidate of boxes) {
          if (candidate.id === from?.id || candidate.id === to?.id) continue;
          const inside =
            x > candidate.x + 1 &&
            x < candidate.x + candidate.width - 1 &&
            y > candidate.y + 1 &&
            y < candidate.y + candidate.height - 1;
          if (inside) {
            throw new Error(
              `${diagramName}: 连线 ${edge.from}->${edge.to} 穿过 ${candidate.title}`
            );
          }
        }
      }
    }
  }
}

function assertTextFits(boxes, diagramName) {
  for (const item of boxes) {
    const maxChars = Math.floor((item.width - 24) / 6.7);
    for (const line of [item.title, ...item.attributes, ...item.methods]) {
      if (line.length > maxChars + 10) {
        throw new Error(
          `${diagramName}: 类框文本可能溢出 ${item.title}: ${line}`
        );
      }
    }
  }
}

function escapeXml(value) {
  return value
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;');
}

function renderSvg(diagram) {
  assertNoOverlap(diagram.boxes, diagram.name);
  assertEdgesClear(diagram.boxes, diagram.edges, diagram.name);
  assertTextFits(diagram.boxes, diagram.name);

  const lines = [];
  lines.push(
    `<svg xmlns="http://www.w3.org/2000/svg" width="${diagram.width}" height="${diagram.height}" viewBox="0 0 ${diagram.width} ${diagram.height}">`
  );
  lines.push(`
    <defs>
      <filter id="shadow" x="-10%" y="-10%" width="120%" height="120%">
        <feDropShadow dx="0" dy="3" stdDeviation="4" flood-color="#1f355f" flood-opacity="0.10"/>
      </filter>
      <marker id="open-arrow" markerWidth="12" markerHeight="12" refX="10" refY="6" orient="auto">
        <path d="M1 1 L10 6 L1 11" fill="none" stroke="#47617f" stroke-width="1.7"/>
      </marker>
      <marker id="triangle" markerWidth="14" markerHeight="14" refX="12" refY="7" orient="auto">
        <path d="M1 1 L12 7 L1 13 Z" fill="#ffffff" stroke="#1f3150" stroke-width="1.6"/>
      </marker>
    </defs>
    <style>
      .canvas { fill: #f8fafc; }
      .title { font: 700 24px "Microsoft YaHei", "Segoe UI", sans-serif; fill: #172033; }
      .subtitle { font: 12px "Microsoft YaHei", "Segoe UI", sans-serif; fill: #69778d; }
      .box { fill: #ffffff; stroke: #6c7f9d; stroke-width: 1.5; filter: url(#shadow); }
      .interface { fill: #f5f8ff; stroke: #315fa7; stroke-width: 1.7; }
      .divider { stroke: #d9e1ec; stroke-width: 1; }
      .class-name { font: 700 14px "Microsoft YaHei", "Segoe UI", sans-serif; fill: #13213a; text-anchor: middle; }
      .stereotype { font: 11px "Segoe UI", sans-serif; fill: #5b6f91; text-anchor: middle; }
      .member { font: 11px Consolas, "Courier New", monospace; fill: #33445d; }
      .edge { fill: none; stroke: #47617f; stroke-width: 1.5; }
      .dependency { stroke-dasharray: 7 5; }
      .realization { stroke-dasharray: 8 5; stroke: #263b59; }
      .edge-label { font: 11px "Microsoft YaHei", sans-serif; fill: #44546e; }
      .label-bg { fill: #f8fafc; }
    </style>
    <rect class="canvas" width="${diagram.width}" height="${diagram.height}"/>
    <text class="title" x="34" y="35">${escapeXml(diagram.title)}</text>
    <text class="subtitle" x="34" y="53">依据当前仓库真实类型生成；虚线为依赖/实现，实线为领域关联</text>
  `);

  for (const edge of diagram.edges) {
    const path = edge.points.map(([x, y]) => `${x},${y}`).join(' ');
    const css = edge.kind === 'association' ? 'edge' : `edge ${edge.kind}`;
    const marker =
      edge.kind === 'realization'
        ? 'url(#triangle)'
        : edge.kind === 'association'
          ? 'url(#open-arrow)'
          : 'url(#open-arrow)';
    lines.push(
      `<polyline class="${css}" points="${path}" marker-end="${marker}"/>`
    );
    if (edge.label) {
      lines.push(
        `<text class="edge-label" x="${edge.labelX}" y="${edge.labelY}">${escapeXml(edge.label)}</text>`
      );
    }
  }

  for (const item of diagram.boxes) {
    const headerHeight = item.stereotype ? 58 : 40;
    const attributeTop = item.y + headerHeight;
    const attributeHeight = Math.max(item.attributes.length * 17 + 12, 28);
    const methodTop = attributeTop + attributeHeight;
    lines.push(
      `<rect class="box ${item.interface ? 'interface' : ''}" x="${item.x}" y="${item.y}" width="${item.width}" height="${item.height}" rx="9"/>`
    );
    if (item.stereotype) {
      lines.push(
        `<text class="stereotype" x="${item.x + item.width / 2}" y="${item.y + 18}">${escapeXml(item.stereotype)}</text>`
      );
    }
    lines.push(
      `<text class="class-name" x="${item.x + item.width / 2}" y="${item.y + (item.stereotype ? 38 : 25)}">${escapeXml(item.title)}</text>`
    );
    lines.push(
      `<line class="divider" x1="${item.x}" y1="${attributeTop}" x2="${item.x + item.width}" y2="${attributeTop}"/>`
    );
    item.attributes.forEach((attribute, index) => {
      lines.push(
        `<text class="member" x="${item.x + 11}" y="${attributeTop + 18 + index * 17}">${escapeXml(attribute)}</text>`
      );
    });
    lines.push(
      `<line class="divider" x1="${item.x}" y1="${methodTop}" x2="${item.x + item.width}" y2="${methodTop}"/>`
    );
    item.methods.forEach((method, index) => {
      lines.push(
        `<text class="member" x="${item.x + 11}" y="${methodTop + 18 + index * 17}">${escapeXml(method)}</text>`
      );
    });
  }
  lines.push('</svg>');
  return lines.join('\n');
}

await mkdir(outputDirectory, { recursive: true });
const browser = await chromium.launch({ channel: 'msedge', headless: true });
try {
  for (const diagram of diagrams) {
    const svg = renderSvg(diagram);
    const svgPath = resolve(outputDirectory, `${diagram.name}.svg`);
    const pngPath = resolve(outputDirectory, `${diagram.name}.png`);
    await writeFile(svgPath, svg, 'utf8');
    const page = await browser.newPage({
      viewport: { width: diagram.width, height: diagram.height },
      deviceScaleFactor: 1
    });
    await page.goto(pathToFileURL(svgPath).href);
    await page.screenshot({ path: pngPath, fullPage: true });
    await page.close();
    console.log(`generated ${diagram.name}.svg/png`);
  }
} finally {
  await browser.close();
}
