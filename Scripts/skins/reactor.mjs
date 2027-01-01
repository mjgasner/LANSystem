// Draws the bundled "Reactor" skin: node Scripts/skins/reactor.mjs [output folder]
// Needs Playwright with Chromium. Shapes here and in skin.json come from the same constants,
// so the artwork, the window outline and the click areas can't drift apart.
import { createRequire } from 'node:module';
import { mkdirSync, writeFileSync } from 'node:fs';
import { execSync } from 'node:child_process';
import path from 'node:path';

let chromium;
try { ({ chromium } = await import('playwright')); }
catch { ({ chromium } = createRequire(path.join(execSync('npm root -g').toString().trim(), 'x.js'))('playwright')); }

const out = path.resolve(process.argv[2] ?? 'LANCommander.Launcher/Assets/Skins/Reactor');
mkdirSync(out, { recursive: true });

const W = 1220, H = 760, SCALE = 2;
// The shapes were drawn 40 units narrower; everything right of the display moves over
const wide = d => d.replace(/(-?[\d.]+) (-?[\d.]+)/g, (_, x, y) => `${+x > 760 ? +x + 40 : x} ${y}`);
const pod = { x: 104, y: 380, r: 100 };
const circle = (x, y, r) => `M ${x - r} ${y} A ${r} ${r} 0 1 1 ${x + r} ${y} A ${r} ${r} 0 1 1 ${x - r} ${y} Z`;

const hull = wide('M 190 300 C 194 220 196 170 186 128 C 172 78 146 38 88 6 C 160 6 232 22 292 34 C 338 40 350 8 402 6 L 704 6 C 756 8 766 40 806 48 C 862 58 900 50 940 30 C 988 4 1052 2 1098 26 C 1142 50 1162 96 1150 146 C 1142 182 1116 196 1116 240 L 1116 290 C 1116 336 1176 352 1176 436 C 1176 520 1124 552 1118 606 C 1116 664 1158 694 1176 756 C 1122 726 1080 716 1020 716 C 942 716 902 754 820 754 L 444 754 C 372 754 340 720 280 716 C 222 712 180 732 106 756 C 146 712 176 680 184 624 C 190 570 192 520 190 460 Z');
const tubeTop = 'M 132 16 L 164 50 C 72 92 42 182 66 300 L 38 312 C 4 176 40 62 132 16 Z';
const tubeBottom = 'M 38 448 L 66 460 C 42 572 72 672 156 722 L 130 754 C 38 690 4 566 38 448 Z';
// Wound the other way, so the nonzero rule leaves it open
const cutout = wide('M 1128 376 C 1116 430 1116 486 1126 536 C 1166 486 1164 412 1128 376 Z');
const outline = `F1 ${hull} ${circle(pod.x, pod.y, pod.r)} ${tubeTop} ${tubeBottom} ${cutout}`;

const content = { x: 205, y: 96, w: 920, h: 560 };
const contentShape = wide('M 233 96 L 1033 96 C 1062 96 1085 119 1085 148 L 1085 628 L 1057 656 L 225 656 L 205 636 L 205 124 Z');

const polar = (r, deg) => [pod.x + r * Math.cos(deg * Math.PI / 180), pod.y + r * Math.sin(deg * Math.PI / 180)].map(v => +v.toFixed(2));
const petal = mid => {
    const [a, b] = [mid - 40, mid + 40], [ro, ri] = [86, 42];
    return `M ${polar(ro, a).join(' ')} A ${ro} ${ro} 0 0 1 ${polar(ro, b).join(' ')} L ${polar(ri, b - 3).join(' ')} A ${ri} ${ri} 0 0 0 ${polar(ri, a + 3).join(' ')} Z`;
};

const icons = {
    library: '<path d="M-9-9h7v7h-7zM2-9h7v7h-7zM-9 2h7v7h-7zM2 2h7v7h-7z"/>',
    depot: '<path d="M-10-5L0-10 10-5 10 6 0 11-10 6zM-10-5L0 0 10-5M0 0V11" fill="none" stroke-width="2.2" stroke-linejoin="round"/>',
    downloads: '<path d="M0-10V4M-6-2L0 4 6-2M-9 9H9" fill="none" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round"/>',
    settings: '<circle r="5.5" fill="none" stroke-width="3"/><path d="M0-11V-7M0 7V11M-11 0H-7M7 0H11M-7.8-7.8L-5-5M5 5L7.8 7.8M-7.8 7.8L-5 5M5-5L7.8-7.8" fill="none" stroke-width="3" stroke-linecap="round"/>',
    refresh: '<path d="M8-5A9.5 9.5 0 1 0 9.5 1M9-11V-4H2" fill="none" stroke-width="2.8" stroke-linecap="round" stroke-linejoin="round"/>',
    minimize: '<path d="M-6 4H6" fill="none" stroke-width="3" stroke-linecap="round"/>',
    menu: '<circle cy="-4" r="4.2"/><path d="M-8 9C-8 1 8 1 8 9Z"/>',
    close: '<path d="M-6-6L6 6M6-6L-6 6" fill="none" stroke-width="3.4" stroke-linecap="round"/>',
    back: '<path d="M4-8L-5 0 4 8" fill="none" stroke-width="3.4" stroke-linecap="round" stroke-linejoin="round"/>',
    chat: '<path d="M-10-7H10V5H0L-6 10V5H-10Z" stroke-linejoin="round"/>',
};

const at = polar.bind(null, 64);
const buttons = [
    { id: 'library', label: 'My Library', action: 'nav.library', hue: 95, d: petal(-90), c: at(-90), selected: true },
    { id: 'depot', label: 'Depot', action: 'nav.depot', hue: 95, d: petal(0), c: at(0), selected: true },
    { id: 'downloads', label: 'Downloads', action: 'nav.downloads', hue: 95, d: petal(90), c: at(90), selected: true },
    { id: 'settings', label: 'Settings', action: 'nav.settings', hue: 95, d: petal(180), c: at(180), selected: true },
    { id: 'refresh', label: 'Refresh library', action: 'library.refresh', hue: 30, d: circle(pod.x, pod.y, 34), c: [pod.x, pod.y] },
    { id: 'minimize', label: 'Minimize', action: 'window.minimize', hue: 200, d: circle(1012, 58, 16), c: [1012, 58] },
    { id: 'menu', label: 'Profile and menu', action: 'window.menu', hue: 95, d: circle(1058, 48, 21), c: [1058, 48] },
    { id: 'close', label: 'Close', action: 'window.close', hue: 2, d: circle(1114, 64, 25), c: [1114, 64] },
    { id: 'back', label: 'Back', action: 'nav.back', hue: 200, d: circle(392, 706, 21), c: [392, 706] },
    { id: 'chat', label: 'Chat', action: 'chat.open', hue: 95, d: circle(880, 700, 23), c: [880, 700] },
];

const defs = `
<linearGradient id="chrome" x1="0" y1="0" x2=".25" y2="1"><stop offset="0" stop-color="#e9f2f5"/><stop offset=".14" stop-color="#8a9aa3"/><stop offset=".3" stop-color="#3a454d"/><stop offset=".48" stop-color="#6e7f88"/><stop offset=".62" stop-color="#232b31"/><stop offset=".82" stop-color="#7f9099"/><stop offset="1" stop-color="#1c2328"/></linearGradient>
<linearGradient id="tube" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#1d2a10"/><stop offset=".4" stop-color="#b8ff4d"/><stop offset=".6" stop-color="#5fae12"/><stop offset="1" stop-color="#162109"/></linearGradient>
<radialGradient id="bowl"><stop offset="0" stop-color="#d9ff7a"/><stop offset=".38" stop-color="#4f9110"/><stop offset=".7" stop-color="#0d1a08"/><stop offset="1" stop-color="#020402"/></radialGradient>
<linearGradient id="lcd" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#050b04"/><stop offset="1" stop-color="#16290c"/></linearGradient>
<linearGradient id="glare" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fff" stop-opacity=".5"/><stop offset="1" stop-color="#fff" stop-opacity=".03"/></linearGradient>
<pattern id="scan" width="4" height="3" patternUnits="userSpaceOnUse"><rect width="4" height="1" fill="#000" opacity=".35"/></pattern>
<filter id="bevel" x="-10%" y="-10%" width="120%" height="120%" color-interpolation-filters="sRGB">
 <feGaussianBlur in="SourceAlpha" stdDeviation="7" result="b"/>
 <feDiffuseLighting in="b" surfaceScale="11" diffuseConstant="1.2" lighting-color="#fff" result="d"><feDistantLight azimuth="235" elevation="52"/></feDiffuseLighting>
 <feComposite in="d" in2="SourceGraphic" operator="arithmetic" k1="1.15" k2="0" k3=".12" k4="0" result="lit"/>
 <feSpecularLighting in="b" surfaceScale="8" specularConstant="1.1" specularExponent="26" lighting-color="#f4fff0" result="s"><feDistantLight azimuth="235" elevation="46"/></feSpecularLighting>
 <feComposite in="s" in2="SourceAlpha" operator="in" result="s2"/>
 <feComposite in="lit" in2="s2" operator="arithmetic" k2="1" k3=".9" result="sum"/>
 <feComposite in="sum" in2="SourceAlpha" operator="in"/></filter>
<filter id="small" x="-20%" y="-20%" width="140%" height="140%" color-interpolation-filters="sRGB">
 <feGaussianBlur in="SourceAlpha" stdDeviation="3" result="b"/>
 <feSpecularLighting in="b" surfaceScale="5" specularConstant="1.1" specularExponent="22" lighting-color="#fff" result="s"><feDistantLight azimuth="235" elevation="50"/></feSpecularLighting>
 <feComposite in="s" in2="SourceAlpha" operator="in" result="s2"/><feComposite in="SourceGraphic" in2="s2" operator="arithmetic" k2="1" k3=".75"/></filter>
<filter id="glow" x="-50%" y="-50%" width="200%" height="200%"><feGaussianBlur stdDeviation="5"/></filter>
<filter id="soft" x="-50%" y="-50%" width="200%" height="200%"><feGaussianBlur stdDeviation="2"/></filter>
<clipPath id="all"><path d="${hull} ${circle(pod.x, pod.y, pod.r)} ${tubeTop} ${tubeBottom}"/></clipPath>`;

const seam = narrow => { const d = wide(narrow); return `<path d="${d}" fill="none" stroke="#05080a" stroke-width="3" opacity=".75"/><path d="${d}" transform="translate(1.2 1.6)" fill="none" stroke="#dff" stroke-width="1" opacity=".35"/>`; };
const rivet = (x, y) => `<circle cx="${x}" cy="${y}" r="4.6" fill="#0a0e10"/><circle cx="${x}" cy="${y}" r="3.6" fill="url(#chrome)"/>`;
const vein = narrow => { const d = wide(narrow); return `<path d="${d}" fill="none" stroke="#7dff1f" stroke-width="7" opacity=".5" filter="url(#glow)"/><path d="${d}" fill="none" stroke="#0a1205" stroke-width="6" stroke-linecap="round"/><path d="${d}" fill="none" stroke="#a8ff3e" stroke-width="2.6" stroke-linecap="round"/>`; };
const slot = (x, y, w, a) => `<g transform="translate(${x} ${y}) rotate(${a})"><rect x="${-w / 2}" y="-4" width="${w}" height="8" rx="4" fill="#030503"/><rect x="${-w / 2 + 3}" y="-1.4" width="${w - 6}" height="2.8" rx="1.4" fill="#8bf02c" opacity=".85"/></g>`;

const body = `
<g clip-path="url(#all)">
 <path d="${tubeTop} ${tubeBottom}" fill="url(#tube)" filter="url(#small)"/>
 ${[0, 1, 2, 3, 4, 5].map(i => { const t = [[92, 58, 38], [62, 96, 60], [40, 142, 78], [31, 190, 90], [32, 238, 100], [42, 284, 106]][i]; return `<g transform="translate(${t[0]} ${t[1]}) rotate(${t[2] - 90})"><rect x="-22" y="-4" width="44" height="8" rx="3" fill="url(#chrome)" stroke="#0b0f11"/></g><g transform="translate(${t[0]} ${760 - t[1]}) rotate(${90 - t[2]})"><rect x="-22" y="-4" width="44" height="8" rx="3" fill="url(#chrome)" stroke="#0b0f11"/></g>`; }).join('')}
 <path d="${hull} ${cutout}" fill="url(#chrome)" filter="url(#bevel)"/>
 ${seam('M 300 40 C 330 70 380 82 420 84 L 700 84 C 760 84 800 64 830 56')}
 ${seam('M 1098 176 C 1092 260 1098 300 1108 330')}${seam('M 214 670 C 290 676 330 690 356 744')}${seam('M 1090 640 C 1060 690 990 684 930 744')}
 ${vein('M 128 30 C 178 62 194 104 196 150 L 196 268')}${vein('M 1110 208 C 1096 260 1100 320 1132 350 C 1160 380 1170 470 1132 552')}${vein('M 196 494 L 196 610 C 192 664 170 706 140 736')}
 ${[0, 1, 2, 3].map(i => slot(1130 + i * 13, 96 + i * 13, 44 - i * 4, 42)).join('')}
 ${[0, 1, 2, 3, 4].map(i => slot(1000 + i * 26, 690 + i * 3, 20, 62)).join('')}
 ${rivet(250, 48)}${rivet(876, 74)}${rivet(1140, 300)}${rivet(1142, 612)}${rivet(262, 694)}${rivet(560, 728)}${rivet(720, 728)}${rivet(180, 640)}
 <circle cx="${pod.x}" cy="${pod.y}" r="${pod.r}" fill="url(#chrome)" filter="url(#bevel)"/>
 <circle cx="${pod.x}" cy="${pod.y}" r="90" fill="#020302"/><circle cx="${pod.x}" cy="${pod.y}" r="88" fill="url(#bowl)"/>
 ${Array.from({ length: 24 }, (_, i) => { const [x, y] = polar(95, i * 15); return `<circle cx="${x}" cy="${y}" r="1.8" fill="${i % 3 ? '#10160f' : '#baff52'}"/>`; }).join('')}
</g>
<path d="${contentShape}" fill="#000" stroke="#05080a" stroke-width="17"/><path d="${contentShape}" fill="none" stroke="#98a8b0" stroke-width="11" opacity=".55"/><path d="${contentShape}" fill="none" stroke="#0b1012" stroke-width="8"/>
<path d="${contentShape}" fill="none" stroke="#8dff2a" stroke-width="5" opacity=".6" filter="url(#soft)"/><path d="${contentShape}" fill="#000" stroke="#b6ff57" stroke-width="1.6"/>
<rect x="386" y="17" width="336" height="60" rx="26" fill="#05080a"/><rect x="390" y="21" width="328" height="52" rx="22" fill="url(#lcd)" stroke="#a9bac2" stroke-width="1.6"/>
<rect x="390" y="21" width="328" height="52" rx="22" fill="url(#scan)"/><path d="M 404 25 H 704 C 716 28 716 40 708 42 C 610 50 500 50 400 42 C 392 38 394 28 404 25 Z" fill="url(#glare)" opacity=".5"/>
<rect x="428" y="690" width="412" height="24" rx="12" fill="#04070a" stroke="#a9bac2" stroke-width="1.6"/><rect x="433" y="695" width="402" height="14" rx="7" fill="#0c1807"/><rect x="433" y="695" width="402" height="14" rx="7" fill="url(#scan)"/>
${buttons.slice(5).map(b => `<circle cx="${b.c[0]}" cy="${b.c[1]}" r="${b.d.match(/A ([\d.]+)/)[1] * 1 + 4}" fill="#05080a"/><circle cx="${b.c[0]}" cy="${b.c[1]}" r="${b.d.match(/A ([\d.]+)/)[1] * 1 + 3}" fill="none" stroke="#cfdde3" stroke-width="1.4" opacity=".7"/>`).join('')}`;

const state = {
    normal: { l: 40, s: 72, icon: '#0b1206', glow: 0 },
    hover: { l: 54, s: 92, icon: '#071002', glow: .8 },
    pressed: { l: 26, s: 80, icon: '#eaffc2', glow: .3 },
    selected: { l: 60, s: 100, icon: '#1a1000', glow: 1, hue: 52 },
    disabled: { l: 24, s: 8, icon: '#6d7672', glow: 0 },
};

function sprite(b, name) {
    const v = state[name], h = v.hue ?? b.hue;
    return `<radialGradient id="g" cx=".4" cy=".25" r=".95"><stop offset="0" stop-color="hsl(${h} ${v.s}% ${Math.min(v.l + 34, 94)}%)"/><stop offset=".45" stop-color="hsl(${h} ${v.s}% ${v.l}%)"/><stop offset="1" stop-color="hsl(${h} ${v.s}% ${v.l * .35}%)"/></radialGradient>
 ${v.glow ? `<path d="${b.d}" fill="hsl(${h} 100% 60%)" opacity="${v.glow}" filter="url(#soft)"/>` : ''}
 <path d="${b.d}" fill="url(#g)" stroke="#050804" stroke-width="1.4" filter="url(#small)"/>
 <g transform="translate(${b.c}) ${name === 'pressed' ? 'translate(1 1.5) scale(.94)' : ''}" fill="${v.icon}" stroke="${v.icon}" stroke-width="0">${icons[b.id].replaceAll('/>', ` stroke="${v.icon}"/>`)}</g>`;
}

const browser = await chromium.launch();
const page = await browser.newPage({ viewport: { width: W, height: H }, deviceScaleFactor: SCALE });
const shoot = (inner, clip, file) => page.setContent(`<body style="margin:0;background:transparent"><svg xmlns="http://www.w3.org/2000/svg" width="${W}" height="${H}" style="display:block"><defs>${defs}</defs>${inner}</svg>`)
    .then(() => page.screenshot({ path: path.join(out, file), omitBackground: true, clip }));

await shoot(body, { x: 0, y: 0, width: W, height: H }, 'body.png');
await shoot('<rect x="433" y="695" width="402" height="14" rx="7" fill="#7be01c"/><rect x="433" y="695" width="402" height="6" rx="3" fill="#efffc4" opacity=".75"/>', { x: 433, y: 695, width: 402, height: 14 }, 'progress.png');

const elements = [];
for (const b of buttons) {
    const n = b.d.match(/-?[\d.]+/g).map(Number), pts = [];
    // Bounds from the browser, which handles arcs
    await page.setContent(`<svg xmlns="http://www.w3.org/2000/svg"><path id="p" d="${b.d}"/></svg>`);
    const box = await page.evaluate(() => { const r = document.getElementById('p').getBBox(); return [r.x, r.y, r.width, r.height]; });
    const x = Math.floor(box[0]) - 4, y = Math.floor(box[1]) - 4, width = Math.ceil(box[2]) + 9, height = Math.ceil(box[3]) + 9;
    const images = {};
    for (const s of ['normal', 'hover', 'pressed', 'disabled', ...(b.selected ? ['selected'] : [])]) {
        images[s] = `${b.id}-${s}.png`;
        await shoot(sprite(b, s), { x, y, width, height }, images[s]);
    }
    elements.push({ type: 'button', action: b.action, label: b.label, rect: [x, y, width, height], shape: b.d, images });
}
await browser.close();

elements.push(
    { type: 'text', bind: 'page.title', empty: 'LANCOMMANDER', rect: [412, 25, 286, 26], fontSize: 17, color: '#C8FF6A', align: 'center' },
    { type: 'text', bind: 'launcher.status', empty: 'READY', rect: [412, 49, 220, 18], fontSize: 11, color: '#7FC43A', align: 'left' },
    { type: 'text', bind: 'download.speed', rect: [612, 49, 86, 18], fontSize: 11, color: '#7FC43A', align: 'right' },
    { type: 'progress', bind: 'download.progress', rect: [433, 695, 402, 14], image: 'progress.png' });

writeFileSync(path.join(out, 'skin.json'), JSON.stringify({
    schema: 1, name: 'Reactor', author: 'LAN System', size: [W, H], imageScale: SCALE, body: 'body.png', outline,
    content: { rect: [content.x, content.y, content.w, content.h], shape: contentShape }, elements,
}, null, 2) + '\n');
