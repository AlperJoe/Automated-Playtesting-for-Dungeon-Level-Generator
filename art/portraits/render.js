const { chromium } = require('playwright'); const fs = require('fs');
(async () => {
  const b = await chromium.launch(); const p = await b.newPage({ viewport: { width: 600, height: 720 } });
  for (const n of ['regular', 'coward', 'killer', 'runner', 'hunter']) {
    await p.setContent('<html><body style="margin:0">' + fs.readFileSync('agent-' + n + '.svg', 'utf8') + '</body></html>');
    await p.screenshot({ path: 'agent-' + n + '.png', clip: { x: 0, y: 0, width: 600, height: 720 } });
  }
  await b.close();
})();
