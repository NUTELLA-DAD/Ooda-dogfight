// Films the opening logos for the boot screen from Kenny's Lost Wingman site, so the game shows the same animations.
//
// The site (the "Lost Wingman" artifact on claude.ai) draws its scenes on a canvas, driven by a film clock of 60
// frames a second that normally follows the page's scroll. It exposes window.__draw(frame, clock), so this script
// opens a copy, stops its own clock, steps the frames one by one and takes a picture of each, then joins them with
// ffmpeg into two films in Assets/OODA/Resources/Logos/:
//   RejoinCo.mp4     1920x1080: the four-ship flies in, the yellow wingman loops the cloud writing LOST, the
//                    formation writes WINGMAN and rejoins under "Rejoin Co." (site frames 28 to 480)
//   OodaFurball.mp4  1920x1080, two halves: on the left the red and blue planes loop into the two O's of OODA and
//                    OODA_LINE comes up under it (frames 640 to 860); then on the right the red plane pulls round the
//                    cloud, the blue one pulls into its turn, and FURBALL! comes up (frames 990 to 1140)
// Every scene is filmed on the OODA page's night navy, its navy ink turned cream (see the patch below).
// Both are 30 frames a second and end on a one-second hold of their last picture.
//
// Run from any folder, with Node, Playwright and ffmpeg:
//   node film_logos.js <the site's index.html, saved from the artifact>
// The page is patched only in a temporary copy beside it: the scroll clock is switched off, the OODA-to-FURBALL
// wipe is skipped (so FURBALL draws on its own), and the page's buttons and scroll cue are hidden.
const fs = require('fs'), path = require('path'), os = require('os'), { execFileSync } = require('child_process');
const { chromium } = require('playwright');

const site = process.argv[2];
if (!site) { console.error('usage: node film_logos.js <Lost Wingman index.html>'); process.exit(1); }
const out = path.join(__dirname, '..', '..', '..', 'Assets', 'OODA', 'Resources', 'Logos');
const FPS = 30, STEP = 60 / FPS, HOLD = FPS;   // film frames per picture; a one-second hold at the end
const NIGHT = '#05162a';                       // the OODA page's night navy, the ground of every film
// the line under OODA, in the style of FURBALL!'s "Competitive turn-based dogfighting"
const OODA_LINE = 'Flight model and AI engine';

// patch a copy of the page
let html = fs.readFileSync(site, 'utf8');
const swap = (a, b) => { if (html.split(a).length !== 2) throw new Error('the page changed: cannot find ' + a); html = html.replace(a, b); };
swap('requestAnimationFrame(t=>{last=t;tick(t)});', '');   // our frames only
swap('k=clamp(q/74);', 'k=1;');                             // FURBALL without the wipe from the OODA page
html = html.replace('</style>', '#cue,#again,#cta,#j8{display:none!important}</style>');
// every scene on the night navy of the OODA page: the cream ground turns navy, and the navy ink (WINGMAN, the crew,
// the cloud's outline, the words) turns cream, as on the logo's "On navy" version
html = html.split("'#fdf7ee'").join("'" + NIGHT + "'");
swap("CREAM=[253,247,238]", "CREAM=[5,22,42]");
swap("NAVY='#062c49', NAVY3=[6,44,73]", "NAVY='#fdf7ee', NAVY3=[253,247,238]");
html = html.replace('--cream:#fdf7ee;', '--cream:' + NIGHT + ';').replace('--navy:#062c49;', '--navy:#fdf7ee;');
const work = fs.mkdtempSync(path.join(os.tmpdir(), 'logos-'));
const page = path.join(path.dirname(path.resolve(site)), '.film_logos.html');
fs.writeFileSync(page, html);

async function film(browser, w, h, from, to, hide, name) {
  const p = await browser.newPage({ viewport: { width: w, height: h } });
  await p.goto('file://' + page);
  await p.waitForTimeout(1500);   // the embedded fonts and pictures
  if (hide) await p.addStyleTag({ content: hide + '{opacity:0!important;visibility:hidden!important}' });
  if (name === 'ooda') await p.evaluate(line => {   // the page's own fade-in under the logo, with our one line
    const o = document.getElementById('o');
    o.innerHTML = '<p style="margin:0;text-align:center;color:#f5f8ff;font:italic 800 clamp(17px,min(5.1vw,4vh),34px)/1.15 \'Exo 2\',system-ui,sans-serif"></p>';
    o.firstChild.textContent = line;
  }, OODA_LINE);
  const dir = path.join(work, name); fs.mkdirSync(dir);
  let i = 0;
  for (let f = from; f <= to; f += STEP) {
    await p.evaluate(f => window.__draw(f, f / 60), f);
    await p.screenshot({ path: path.join(dir, String(i++).padStart(4, '0') + '.png') });
  }
  await p.close();
  return [dir, i];
}

(async () => {
  const browser = await chromium.launch();
  const [studio] = await film(browser, 1920, 1080, 28, 480, '', 'studio');
  const [ooda, oodaN] = await film(browser, 960, 1080, 640, 860, '#p', 'ooda');
  const [furball] = await film(browser, 960, 1080, 990, 1140, '#fbl,#fb .sr,#fb .free,#fb .soon', 'furball');
  await browser.close();
  fs.unlinkSync(page);
  const enc = ['-c:v', 'libx264', '-crf', '20', '-preset', 'slow', '-movflags', '+faststart'];
  execFileSync('ffmpeg', ['-loglevel', 'error', '-y', '-framerate', FPS, '-i', path.join(studio, '%04d.png'),
    '-vf', `tpad=stop_mode=clone:stop=${HOLD},format=yuv420p`, ...enc, path.join(out, 'RejoinCo.mp4')].map(String));
  // the left half holds OODA's last picture while FURBALL draws; the right half holds its first until then
  execFileSync('ffmpeg', ['-loglevel', 'error', '-y', '-framerate', FPS, '-i', path.join(ooda, '%04d.png'),
    '-framerate', FPS, '-i', path.join(furball, '%04d.png'), '-filter_complex',
    `[0]tpad=stop_mode=clone:stop=9999[l];[1]tpad=start_mode=clone:start=${oodaN}:stop_mode=clone:stop=${HOLD}[r];[l][r]hstack=shortest=1,format=yuv420p`,
    ...enc, path.join(out, 'OodaFurball.mp4')].map(String));
  fs.rmSync(work, { recursive: true, force: true });
  console.log('wrote RejoinCo.mp4 and OodaFurball.mp4 to ' + out);
})();
