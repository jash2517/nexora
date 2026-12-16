#!/usr/bin/env node
import fs from 'node:fs';
import path from 'node:path';

const targetDir = process.argv[2];
if (!targetDir || !fs.existsSync(targetDir)) {
  console.error('Usage: node scripts/check-snapshots.mjs <snapshot-output-dir>');
  process.exit(2);
}

const reportPath = path.join(targetDir, 'smoke-report.json');
if (!fs.existsSync(reportPath)) {
  console.error(`Missing smoke-report.json in ${targetDir}`);
  process.exit(1);
}

const report = JSON.parse(fs.readFileSync(reportPath, 'utf8'));
if (report.status !== 'PASS') {
  console.error(`Smoke report status is ${report.status}, expected PASS`);
  process.exit(1);
}

const requiredImages = [
  '01-collapsed-resting.png',
  '02-expanded-media.png',
  '03-expanded-volume.png',
  '04-expanded-stats.png',
  '05-expanded-notes.png',
  '06-expanded-ai-disconnected.png',
  '07-settings-appearance.png',
  '08-settings-features.png',
  '09-settings-layout.png',
  '10-settings-ai-off.png',
  '10b-settings-ai-byok.png',
  '10c-settings-ai-local-llama.png',
  '11-expanded-pomodoro.png',
  '12-expanded-habits.png',
  '13-expanded-clipboard.png',
  '14-expanded-filetray-qr.png',
  '15-expanded-tasks.png',
  '16-theme-emerald-pill.png',
  '17-theme-emerald-expanded.png',
  '18-theme-amber-expanded.png',
  '19-theme-rose-settings.png'
];

const PNG_SIG = Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]);
const secretRegex = /(gsk_[A-Za-z0-9]{20,}|AIza[0-9A-Za-z\-_]{25,}|ghp_[A-Za-z0-9]{20,})/;

const reportText = fs.readFileSync(reportPath, 'utf8');
if (secretRegex.test(reportText)) {
  console.error('Sensitive token pattern detected in smoke-report.json!');
  process.exit(1);
}

let verified = 0;
for (const file of requiredImages) {
  const full = path.join(targetDir, file);
  if (!fs.existsSync(full)) {
    console.error(`Missing required snapshot: ${file}`);
    process.exit(1);
  }
  const buf = fs.readFileSync(full);
  if (buf.length < 24 || !buf.subarray(0, 8).equals(PNG_SIG)) {
    console.error(`Invalid PNG signature or truncated file: ${file}`);
    process.exit(1);
  }
  const width = buf.readUInt32BE(16);
  const height = buf.readUInt32BE(20);
  if (width < 50 || height < 20) {
    console.error(`Suspicious image dimensions (${width}x${height}) in ${file}`);
    process.exit(1);
  }
  console.log(`OK ${file} (${width}x${height}, ${buf.length} bytes)`);
  verified++;
}

console.log(`Snapshot verification PASS (${verified} PNGs + smoke-report.json verified, 0 secrets).`);
