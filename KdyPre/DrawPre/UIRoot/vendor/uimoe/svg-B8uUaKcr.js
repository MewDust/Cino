// src/svg/palette.ts
var e = {
	sakura: {
		base: "#ff8fbf",
		deep: "#ff4f9a",
		soft: "#ffe1ef"
	},
	mint: {
		base: "#5fd8b4",
		deep: "#1fb48a",
		soft: "#d8f8ee"
	},
	sora: {
		base: "#6ec3ff",
		deep: "#2f9bf0",
		soft: "#ddf1ff"
	},
	lemon: {
		base: "#ffd84d",
		deep: "#f0b400",
		soft: "#fff6cf"
	},
	lavender: {
		base: "#b99bff",
		deep: "#8a63f5",
		soft: "#efe7ff"
	},
	peach: {
		base: "#ffaa80",
		deep: "#ff7a45",
		soft: "#ffeadf"
	}
}, t = Object.keys(e), n = "#5b3a5e", r = "#fffaf5";
function i(t, n = "sakura") {
	return t ? typeof t == "object" ? t : t in e ? e[t] : {
		base: t,
		deep: t,
		soft: t
	} : e[n];
}
// src/svg/util.ts
function a(e) {
	return String(e).replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;").replace(/"/g, "&quot;").replace(/'/g, "&#39;");
}
function o(e) {
	return Number.isInteger(e) ? String(e) : e.toFixed(2).replace(/\.?0+$/, "");
}
function s(e) {
	let t = e >>> 0;
	return () => {
		t = t + 0x6d2b79f5 >>> 0;
		let e = t;
		return e = Math.imul(e ^ e >>> 15, e | 1), e ^= e + Math.imul(e ^ e >>> 7, e | 61), ((e ^ e >>> 14) >>> 0) / 4294967296;
	};
}
function c(e) {
	let t = 0x811c9dc5;
	for (let n = 0; n < e.length; n++) t = Math.imul(t ^ e.charCodeAt(n), 16777619);
	return t >>> 0;
}
var l = 0;
function u(e = "moe") {
	return l = (l + 1) % 1e6, `${e}${l.toString(36)}`;
}
function d(e, t, n) {
	let r = n * .18;
	return `M${o(e)} ${o(t - n)}C${o(e + r)} ${o(t - r)} ${o(e + r)} ${o(t - r)} ${o(e + n)} ${o(t)}C${o(e + r)} ${o(t + r)} ${o(e + r)} ${o(t + r)} ${o(e)} ${o(t + n)}C${o(e - r)} ${o(t + r)} ${o(e - r)} ${o(t + r)} ${o(e - n)} ${o(t)}C${o(e - r)} ${o(t - r)} ${o(e - r)} ${o(t - r)} ${o(e)} ${o(t - n)}Z`;
}
function f(e, t, n) {
	let r = t - n * .55;
	return `M${o(e)} ${o(t + n * .85)}C${o(e - n * 1.35)} ${o(t)} ${o(e - n * .95)} ${o(r - n * .75)} ${o(e)} ${o(r)}C${o(e + n * .95)} ${o(r - n * .75)} ${o(e + n * 1.35)} ${o(t)} ${o(e)} ${o(t + n * .85)}Z`;
}
function p(e, t, n, r = .5) {
	let i = "";
	for (let a = 0; a < 10; a++) {
		let s = a % 2 == 0 ? n : n * r, c = -Math.PI / 2 + a * Math.PI / 5;
		i += `${a === 0 ? "M" : "L"}${o(e + Math.cos(c) * s)} ${o(t + Math.sin(c) * s)}`;
	}
	return i + "Z";
}
function m(e, t, n, r = "") {
	return `<svg xmlns="http://www.w3.org/2000/svg" width="${o(e)}" height="${o(t)}" viewBox="0 0 ${o(e)} ${o(t)}"${r ? " " + r : ""}>${n}</svg>`;
}
// src/svg/glyphs.ts
var h = 36, g = 56, _ = {
	0: {
		d: "M18 6C27 6 30 15 30 28C30 41 27 50 18 50C9 50 6 41 6 28C6 15 9 6 18 6Z",
		hi: [8.4, 17]
	},
	1: {
		d: "M11 14L20 6V50",
		hi: [20, 14]
	},
	2: {
		d: "M7 16C7 9.5 12 6 18 6C25 6 30 10 30 17C30 26 21 33 7 50H30",
		hi: [9, 11]
	},
	3: {
		d: "M7 11C10 7.5 14 6 18 6C25 6 29 10 29 16C29 22.5 24 27 16 27C25 27 30 32 30 39C30 46 25 50 18 50C13 50 9 48 6 45",
		hi: [11, 7.6]
	},
	4: {
		d: "M24 50V6L6 36H31",
		hi: [24, 13]
	},
	5: {
		d: "M29 6H11L8.5 25C11 23 14 22 18 22C25 22 30 27.5 30 36C30 45 25 50 17.5 50C12 50 8.5 48 6 45",
		hi: [16, 6]
	},
	6: {
		d: "M27 8C24.5 6.5 22 6 19.5 6C10 6 6 16 6 30C6 43 10 50 18 50C25 50 30 45 30 37C30 29 25 24 18 24C12 24 7.5 28 6 33",
		hi: [8.6, 17]
	},
	7: {
		d: "M6 6H30C22 18 17.5 32 15.5 50",
		hi: [12, 6]
	},
	8: {
		d: "M18 27C11 27 7.5 23 7.5 16.5C7.5 10 12 6 18 6C24 6 28.5 10 28.5 16.5C28.5 23 25 27 18 27C10.5 27 6 32 6 38.5C6 45 11 50 18 50C25 50 30 45 30 38.5C30 32 25.5 27 18 27Z",
		hi: [9.5, 11]
	},
	9: {
		d: "M9 48C11.5 49.5 14 50 16.5 50C26 50 30 40 30 26C30 13 26 6 18 6C11 6 6 11 6 19C6 27 11 32 18 32C24 32 28.5 28 30 23",
		hi: [8.5, 12]
	}
}, v = {
	0: [
		"01110",
		"10001",
		"10001",
		"10001",
		"10001",
		"10001",
		"01110"
	],
	1: [
		"00100",
		"01100",
		"10100",
		"00100",
		"00100",
		"00100",
		"11111"
	],
	2: [
		"01110",
		"10001",
		"00001",
		"00110",
		"01000",
		"10000",
		"11111"
	],
	3: [
		"01110",
		"10001",
		"00001",
		"00110",
		"00001",
		"10001",
		"01110"
	],
	4: [
		"00010",
		"00110",
		"01010",
		"10010",
		"11111",
		"00010",
		"00010"
	],
	5: [
		"11111",
		"10000",
		"11110",
		"00001",
		"00001",
		"10001",
		"01110"
	],
	6: [
		"00110",
		"01000",
		"10000",
		"11110",
		"10001",
		"10001",
		"01110"
	],
	7: [
		"11111",
		"00001",
		"00010",
		"00100",
		"01000",
		"01000",
		"01000"
	],
	8: [
		"01110",
		"10001",
		"10001",
		"01110",
		"10001",
		"10001",
		"01110"
	],
	9: [
		"01110",
		"10001",
		"10001",
		"01111",
		"00001",
		"00010",
		"01100"
	]
};
function y(e, t, n, r, i, a) {
	let s = _[e] ?? _[0], c = r / 56, l = t - 18 * c, u = n - 28 * c, d = `<g transform="translate(${o(l)} ${o(u)}) scale(${o(c)})" fill="none" stroke-linecap="round" stroke-linejoin="round">`;
	for (let [e, t] of i) d += `<path d="${s.d}" stroke="${e}" stroke-width="${o(t)}"/>`;
	if (a) {
		let e = i.length ? i[i.length - 1][1] : 8;
		d += `<circle cx="${o(s.hi[0])}" cy="${o(s.hi[1])}" r="${o(Math.max(1.1, e * .2))}" fill="${a}"/>`;
	}
	return d + "</g>";
}
var b = [
	23,
	39,
	50,
	98,
	71,
	94,
	85,
	32,
	45,
	43,
	48,
	93,
	27,
	47,
	29,
	39,
	76,
	67,
	74,
	76,
	75,
	77,
	71,
	75,
	75,
	77,
	29,
	29,
	61,
	90,
	59,
	93,
	103,
	87,
	83,
	89,
	79,
	84,
	84,
	92,
	88,
	29,
	73,
	85,
	83,
	98,
	91,
	92,
	82,
	91,
	86,
	79,
	89,
	82,
	89,
	98,
	94,
	93,
	86,
	42,
	39,
	42,
	62,
	67,
	60,
	73,
	68,
	66,
	66,
	69,
	56,
	62,
	66,
	26,
	58,
	63,
	46,
	91,
	67,
	69,
	71,
	69,
	50,
	66,
	59,
	69,
	71,
	91,
	76,
	73,
	72,
	36,
	34,
	35,
	94
];
function x(e) {
	let t = e.codePointAt(0) ?? 32;
	return t >= 32 && t <= 126 ? b[t - 32] / 100 : t >= 11904 ? 1 : t >= 192 && t < 8192 ? .78 : .9;
}
function S(e) {
	let t = 0;
	for (let n of e) t += x(n);
	return t;
}
// src/svg/safe.ts
function ee(e) {
	return e ? `<style><![CDATA[${e.replace(/]]>/g, "]] >").replace(/<\/style/gi, "<\\/style")}]]></style>` : "";
}
var C = "font-weight=\"700\" style=\"font-synthesis:none\"";
function w(e) {
	return {
		base: a(e.base),
		deep: a(e.deep),
		soft: a(e.soft)
	};
}
// src/svg/counter.ts
var T = [
	"mochi",
	"pixel",
	"heart",
	"star",
	"candy",
	"bubble",
	"rainbow",
	"neko"
], E = (e, t) => [
	-1,
	.7,
	-.4,
	1,
	-.75,
	.5,
	-.9
][e % 7] * t;
function D(e, t, n, r, i, a, o = 13, s = 7) {
	return y(e, t, n, r, [[a.ink, o], [i, s]], a.paper);
}
function O(e, t, n, r, i) {
	return "M" + [
		[e + i, t],
		[n - i, t],
		[n - i, t + i],
		[n, t + i],
		[n, r - i],
		[n - i, r - i],
		[n - i, r],
		[e + i, r],
		[e + i, r - i],
		[e, r - i],
		[e, t + i],
		[e + i, t + i]
	].map(([e, t]) => `${o(e)} ${o(t)}`).join("L") + "Z";
}
function k(e, t, n, r, i, a, s = "") {
	let c = "";
	return e.forEach((e, a) => {
		for (let s = 0; s < e.length; s++) e[s] === "1" && (c += `<rect x="${o(t + s * r - i)}" y="${o(n + a * r - i)}" width="${o(r + i * 2)}" height="${o(r + i * 2)}"/>`);
	}), `<g fill="${a}"${s}>${c}</g>`;
}
var A = [
	"01010",
	"11111",
	"11111",
	"01110",
	"00100"
], j = {
	mochi: {
		w: 78,
		gap: 4,
		tone: "sakura",
		tile(e, t, n) {
			let r = t + 39, i = `<path d="M${o(t + 9)} 40L${o(t + 13)} 6L${o(t + 37)} 22Z"/><path d="M${o(t + 69)} 40L${o(t + 65)} 6L${o(t + 41)} 22Z"/>`, a = `<rect x="${o(t + 4)}" y="16" width="70" height="77" rx="30"/>`;
			return `<g transform="rotate(${o(E(n.i, 2.5))} ${o(r)} 58)" stroke-linejoin="round"><g fill="${n.ink}" stroke="${n.ink}" stroke-width="5" transform="translate(0 4)">${i}${a}</g><g fill="${n.tone.soft}" stroke="${n.ink}" stroke-width="5">${i}${a}</g><path d="M${o(t + 15)} 27L${o(t + 16.5)} 13L${o(t + 28)} 21Z M${o(t + 63)} 27L${o(t + 61.5)} 13L${o(t + 50)} 21Z" fill="${n.tone.base}" stroke="${n.tone.base}" stroke-width="3"/><ellipse cx="${o(t + 17)}" cy="31" rx="6" ry="3.4" transform="rotate(-30 ${o(t + 17)} 31)" fill="${n.paper}"/><circle cx="${o(t + 26)}" cy="26" r="2" fill="${n.paper}"/><ellipse cx="${o(t + 14)}" cy="74" rx="6" ry="3.6" fill="${n.tone.base}" opacity=".75"/><ellipse cx="${o(t + 64)}" cy="74" rx="6" ry="3.6" fill="${n.tone.base}" opacity=".75"/>` + D(e, r, 57, 50, n.tone.deep, n) + "</g>";
		}
	},
	pixel: {
		w: 72,
		gap: 4,
		tone: "lavender",
		tile(e, t, n) {
			let r = v[e] ?? v[0], i = t + 16, a = "", s = "";
			return r.forEach((e, t) => {
				for (let n = 0; n < e.length; n++) e[n] === "1" && ((t === 0 || r[t - 1][n] !== "1") && (a += `<rect x="${o(i + n * 8)}" y="${o(24 + t * 8)}" width="8" height="2.5"/>`), (t === r.length - 1 || r[t + 1][n] !== "1") && (s += `<rect x="${o(i + n * 8)}" y="${o(24 + t * 8 + 8 - 2.5)}" width="8" height="2.5"/>`));
			}), `<g shape-rendering="crispEdges"><path d="${O(t, 4, t + 72, 96, 8)}" fill="${n.ink}"/><path d="${O(t, 0, t + 72, 92, 8)}" fill="${n.ink}"/><path d="${O(t + 4, 4, t + 68, 88, 6)}" fill="${n.tone.soft}"/><rect x="${o(t + 8)}" y="8" width="8" height="4" fill="${n.paper}"/><rect x="${o(t + 8)}" y="12" width="4" height="8" fill="${n.paper}"/>` + k(A, t + 51, 9, 2.4, 0, n.tone.base) + k(r, i, 24, 8, 2.5, n.ink) + k(r, i, 24, 8, 0, n.tone.base) + `<g fill="${n.paper}" opacity=".85">${a}</g><g fill="${n.tone.deep}">${s}</g></g>`;
		}
	},
	heart: {
		w: 92,
		gap: 0,
		tone: "sakura",
		tile(e, t, n) {
			let r = t + 46, i = f(r, 54, 42);
			return `<g transform="rotate(${o(E(n.i, 5))} ${o(r)} 54)" stroke-linejoin="round"><path d="${i}" fill="${n.ink}" stroke="${n.ink}" stroke-width="5" transform="translate(0 4)"/><path d="${i}" fill="${n.tone.base}" stroke="${n.ink}" stroke-width="5"/><path d="M${o(r - 30)} 42C${o(r - 32)} 31 ${o(r - 25)} 24 ${o(r - 16)} 24" fill="none" stroke="${n.paper}" stroke-width="5" stroke-linecap="round" opacity=".9"/><circle cx="${o(r - 31)}" cy="50" r="2.5" fill="${n.paper}" opacity=".9"/>` + D(e, r, 50, 42, n.paper, n, 14, 7.5) + "</g>";
		}
	},
	star: {
		w: 96,
		gap: -2,
		tone: "lemon",
		tile(e, t, n) {
			let r = t + 48, i = p(r, 55, 42, .56), a = `rotate(${o(E(n.i, 9))} ${o(r)} 55)`;
			return `<g stroke-linejoin="round"><path d="${i}" transform="translate(0 4) ${a}" fill="${n.ink}" stroke="${n.ink}" stroke-width="16"/><g transform="${a}"><path d="${i}" fill="${n.ink}" stroke="${n.ink}" stroke-width="16"/><path d="${i}" fill="${n.tone.base}" stroke="${n.tone.base}" stroke-width="6"/><path d="M${o(r - 6)} 14L${o(r - 13)} 33" stroke="${n.paper}" stroke-width="4.5" stroke-linecap="round" opacity=".9"/></g>` + D(e, r, 57, 36, n.paper, n, 15, 8) + "</g>";
		}
	},
	candy: {
		w: 72,
		gap: 2,
		tone: "sakura",
		defs: (e) => `<pattern id="${e.id}-stripe" width="14" height="14" patternUnits="userSpaceOnUse" patternTransform="rotate(40)"><rect width="14" height="14" fill="${e.paper}"/><rect width="7" height="14" fill="${e.tone.base}"/></pattern>`,
		tile(e, t, n) {
			let r = t + 36, i = `<path d="M${o(r)} 21L${o(r - 17)} 4Q${o(r)} 10 ${o(r + 17)} 4Z"/><path d="M${o(r)} 75L${o(r - 17)} 92Q${o(r)} 86 ${o(r + 17)} 92Z"/>`, a = `<rect x="${o(t + 7)}" y="16" width="58" height="64" rx="27"/>`;
			return `<g transform="rotate(${o(E(n.i, 3))} ${o(r)} 50)" stroke-linejoin="round"><g fill="${n.ink}" stroke="${n.ink}" stroke-width="5" transform="translate(0 4)">${i}${a}</g><g fill="${n.tone.soft}" stroke="${n.ink}" stroke-width="4.5">${i}</g><path d="M${o(r - 6)} 12L${o(r - 9)} 7M${o(r + 6)} 12L${o(r + 9)} 7M${o(r - 6)} 84L${o(r - 9)} 89M${o(r + 6)} 84L${o(r + 9)} 89" stroke="${n.tone.base}" stroke-width="2.5" stroke-linecap="round"/><rect x="${o(t + 7)}" y="16" width="58" height="64" rx="27" fill="url(#${n.id}-stripe)" stroke="${n.ink}" stroke-width="5"/><path d="M${o(t + 16)} 34V46" stroke="${n.paper}" stroke-width="5" stroke-linecap="round"/>` + D(e, r, 48, 40, n.paper, n, 15, 8) + "</g>";
		}
	},
	bubble: {
		w: 60,
		gap: -4,
		tone: "sora",
		tile(e, t, n) {
			let r = t + 30, i = s(c(e) + n.i * 7919), a = (e, t, r) => `<circle cx="${o(e)}" cy="${o(t)}" r="${o(r)}" fill="${n.paper}" stroke="${n.tone.base}" stroke-width="2"/><circle cx="${o(e - r * .35)}" cy="${o(t - r * .35)}" r="${o(r * .28)}" fill="${n.tone.base}" opacity=".6"/>`, l = n.i % 2 == 0;
			return y(e, r, 54, 72, [[n.ink, 22]]).replace("<g ", "<g opacity=\".22\" ") + y(e, r, 50, 72, [
				[n.paper, 24],
				[n.ink, 14],
				[n.tone.base, 7.5]
			], n.paper) + (l ? a(t + 50 + i() * 4, 12 + i() * 4, 4 + i() * 2) : a(t + 8 + i() * 4, 90 - i() * 4, 3.5 + i() * 2)) + (i() > .5 ? a(t + (l ? 6 : 54), l ? 86 : 10, 2.4) : "");
		}
	},
	rainbow: {
		w: 74,
		gap: 4,
		tone: "sakura",
		tile(e, t, n) {
			let r = t + 37;
			return `<g transform="rotate(${o(E(n.i, 2))} ${o(r)} 50)"><rect x="${o(t + 4)}" y="10" width="66" height="84" rx="24" fill="${n.ink}"/><rect x="${o(t + 4)}" y="6" width="66" height="84" rx="24" fill="${n.tone.base}" stroke="${n.ink}" stroke-width="5"/><rect x="${o(t + 12)}" y="12" width="50" height="16" rx="8" fill="${n.paper}" opacity=".35"/><ellipse cx="${o(t + 18)}" cy="20" rx="5" ry="3" fill="${n.paper}"/><circle cx="${o(t + 61)}" cy="78" r="2.5" fill="${n.paper}" opacity=".8"/>` + D(e, r, 51, 52, n.paper, n, 14, 7.5) + "</g>";
		}
	},
	neko: {
		w: 86,
		gap: 0,
		tone: "peach",
		tile(e, t, n) {
			let r = t + 43, i = `<path d="M${o(t + 8)} 52L${o(t + 10)} 8L${o(t + 36)} 26Z"/><path d="M${o(t + 78)} 52L${o(t + 76)} 8L${o(t + 50)} 26Z"/><ellipse cx="${o(r)}" cy="56" rx="39" ry="36"/>`;
			return `<g transform="rotate(${o(E(n.i, 4))} ${o(r)} 56)" stroke-linejoin="round"><g fill="${n.ink}" stroke="${n.ink}" stroke-width="5" transform="translate(0 4)">${i}</g><g fill="${n.tone.base}" stroke="${n.ink}" stroke-width="5">${i}</g><path d="M${o(t + 15)} 32L${o(t + 16)} 16L${o(t + 28)} 25Z M${o(t + 71)} 32L${o(t + 70)} 16L${o(t + 58)} 25Z" fill="${n.tone.soft}" stroke="${n.tone.soft}" stroke-width="3"/><ellipse cx="${o(r)}" cy="66" rx="25" ry="22" fill="${n.paper}" opacity=".9"/><path d="M${o(t + 4)} 62H${o(t + 14)}M${o(t + 5)} 70L${o(t + 14)} 67M${o(t + 82)} 62H${o(t + 72)}M${o(t + 81)} 70L${o(t + 72)} 67" stroke="${n.ink}" stroke-width="2.5" stroke-linecap="round"/><ellipse cx="${o(t + 20)}" cy="40" rx="5" ry="3" transform="rotate(-30 ${o(t + 20)} 40)" fill="${n.paper}"/>` + D(e, r, 60, 46, n.tone.deep, n, 13, 7) + "</g>";
		}
	}
}, te = [
	"sakura",
	"peach",
	"lemon",
	"mint",
	"sora",
	"lavender"
];
function M(e, t = 0) {
	let n = typeof e == "number" ? Number.isFinite(e) && e > 0 ? Math.floor(e).toString() : "0" : String(e);
	/e/i.test(n) && (n = "0"), n = n.replace(/\D/g, "").replace(/^0+(?=\d)/, "") || "0";
	let r = Math.min(Math.max(0, Math.floor(t) || 0), 32);
	return n.padStart(r, "0").slice(-Math.max(r, 32));
}
function N(t, n = {}) {
	let r = T.includes(n.theme ?? "") ? n.theme : "mochi", s = j[r], l = M(t, n.pad), u = a(n.ink ?? "#5b3a5e"), d = a(n.paper ?? "#fff"), f = n.idPrefix ?? `moec${c(r + l + JSON.stringify(n.tone ?? "")).toString(36)}`, p = l.length, h = 12 + p * s.w + (p - 1) * s.gap, g = w(i(n.tone, s.tone)), _ = n.tones?.length ? n.tones.map((e) => w(i(e))) : te.map((t) => e[t]), v = "", y = "";
	for (let e = 0; e < p; e++) {
		let t = {
			tone: r === "rainbow" && !n.tone ? _[e % _.length] : g,
			ink: u,
			paper: d,
			id: f,
			i: e
		};
		e === 0 && s.defs && (v = s.defs(t)), y += s.tile(l[e], 6 + e * (s.w + s.gap), t);
	}
	let b = n.size ?? 64, x = b / 112, S = n.label ?? l.replace(/^0+(?=\d)/, "");
	return m(h, 112, `<title>${a(S)}</title>${v ? `<defs>${v}</defs>` : ""}${y}`, `role="img" aria-label="${a(S)}" class="moe-counter__svg" data-theme="${r}"`).replace(/width="[^"]*" height="[^"]*"/, `width="${o(h * x)}" height="${o(b)}"`);
}
// src/svg/logo.ts
var P = [
	"sparkle",
	"heart",
	"star",
	"none"
], F = "'Mochiy Pop One', 'M PLUS Rounded 1c', 'Arial Rounded MT Bold', 'Hiragino Maru Gothic ProN', 'Varela Round', system-ui, sans-serif", ne = [
	-.05,
	.035,
	-.02,
	.05,
	-.035,
	.02,
	.045
], re = [
	-6,
	4.5,
	-3,
	5.5,
	-4.5,
	3,
	-5
], ie = /[gjpqy,;()[\]{}|]/, ae = /[A-Zbdfhiklt0-9!?#$%&@]/, oe = [
	"sakura",
	"peach",
	"lemon",
	"mint",
	"sora",
	"lavender"
];
function se(e) {
	return (e.codePointAt(0) ?? 0) >= 11904;
}
function I(e, t = {}) {
	return L(e, t).svg;
}
function L(t, n = {}) {
	let r = n.fontSize ?? 96, l = a(n.ink ?? "#5b3a5e"), u = a(n.paper ?? "#fff"), m = a(n.shadow ?? l), h = n.fontFamily ?? "'Mochiy Pop One', 'M PLUS Rounded 1c', 'Arial Rounded MT Bold', 'Hiragino Maru Gothic ProN', 'Varela Round', system-ui, sans-serif", g = n.bounce ?? !0, _ = P.includes(n.deco ?? "") ? n.deco : "sparkle", v = Array.from(String(t ?? ""));
	v.length || v.push(" ");
	let y = n.sub ? String(n.sub) : "", b = n.idPrefix ?? `moel${c(t + "|" + y + "|" + JSON.stringify([
		n.tone,
		n.rainbow,
		_,
		g,
		r
	])).toString(36)}`, T = s(c(t)), E = r * .13, D = r * .36, O = D / 2 + r * .12, k = -r * .035, A = v.some(se), j = r * (A ? .9 : .84), te = v.some((e) => ie.test(e)) ? r * .24 : A ? r * .1 : r * .02, M = g ? r * .06 : 0, N = n.rainbow ? (n.tones?.length ? n.tones : oe).map((e) => w(i(e))) : [w(i(n.tone, "sakura"))], F = O, I = O + M + j, L = [], R = 0;
	v.forEach((e, i) => {
		let a = n.advances?.[i] ?? x(e) * r;
		if (e.trim()) {
			let n = g ? ne[R % ne.length] * r : 0, o = g ? re[(R + c(t) % 3) % re.length] + (T() - .5) * 2 : 0;
			L.push({
				ch: e,
				idx: i,
				cx: F + a / 2,
				dy: n,
				rot: o,
				tone: R % N.length
			}), R++;
		}
		F += a + k;
	});
	let z = F - k, B = z - O, V = I - j, H = I + te, U = Math.max(11, r * .28), W = (n.subWidth ?? S(y) * U) + U * 2.3, G = U * 1.75, K = H + M + r * .14, q = r * .1, J = Math.max(B, y ? W + q : 0) + O * 2, Y = (J - (B + O * 2)) / 2, X = J / 2, ce = (y ? K + G + q / 2 + r * .04 : H + M + O) + r * .04, Z = "";
	N.forEach((e, t) => {
		Z += `<linearGradient id="${b}-g${t}" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="${e.base}"/><stop offset=".5" stop-color="${e.base}"/><stop offset="1" stop-color="${e.deep}"/></linearGradient>`;
	}), Z += `<linearGradient id="${b}-gl" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="${u}" stop-opacity=".7"/><stop offset=".36" stop-color="${u}" stop-opacity=".22"/><stop offset=".37" stop-color="${u}" stop-opacity="0"/></linearGradient>`;
	let le = (e) => `translate(${o(e.cx + Y)} ${o(I + e.dy)}) rotate(${o(e.rot)} 0 ${o(-r * .4)})`, Q = (e, t = "") => `<text${t}>${a(e.ch)}</text>`, ue = (e) => L.map(e).join(""), de = (e) => {
		let t = n.advances?.[e.idx] ?? x(e.ch) * r, i = -r * (ae.test(e.ch) || se(e.ch) ? .64 : .42), s = -t * .2;
		return Z += `<clipPath id="${b}-c${e.idx}"><text font-family="${a(h)}" font-size="${o(r)}" ${C} text-anchor="middle">${a(e.ch)}</text></clipPath>`, `<g clip-path="url(#${b}-c${e.idx})" fill="${u}"><ellipse cx="${o(s)}" cy="${o(i)}" rx="${o(r * .075)}" ry="${o(r * .034)}" transform="rotate(-38 ${o(s)} ${o(i)})" opacity=".95"/><circle cx="${o(s + r * .085)}" cy="${o(i - r * .06)}" r="${o(r * .02)}" opacity=".95"/></g>`;
	}, $ = `<g font-family="${a(h)}" font-size="${o(r)}" ${C} text-anchor="middle" stroke-linejoin="round" stroke-linecap="round">`;
	if ($ += `<g class="moe-logo__shadow" transform="translate(0 ${o(r * .07)})" fill="${m}" stroke="${m}" stroke-width="${o(D)}" opacity=".22">${ue((e) => `<g transform="${le(e)}">${Q(e)}</g>`)}</g>`, $ += `<g class="moe-logo__sticker" fill="${u}" stroke="${u}" stroke-width="${o(D)}">${ue((e) => `<g transform="${le(e)}">${Q(e)}</g>`)}</g>`, $ += `<g class="moe-logo__letters">${ue((e, t) => `<g transform="${le(e)}"><g class="moe-logo__l" style="--i:${t}">` + Q(e, ` data-moe-i="${e.idx}" fill="url(#${b}-g${e.tone})" stroke="${l}" stroke-width="${o(E)}" paint-order="stroke"`) + Q(e, ` fill="url(#${b}-gl)"`) + de(e) + "</g></g>")}</g>`, $ += "</g>", _ !== "none" && L.length) {
		let t = O + Y, n = z + Y, i = V, a = H, s = N[0], c = N.length > 1 ? e.lemon.base : s.base, m = [
			[
				_,
				t - r * .02,
				i + r * .02,
				r * .2,
				u
			],
			[
				_ === "sparkle" ? "dot" : _,
				t - r * .16,
				i + r * .32,
				r * .075,
				c
			],
			[
				_,
				n + r * .02,
				i - r * .02,
				r * .15,
				c
			],
			[
				_ === "sparkle" ? "heart" : "sparkle",
				n + r * .06,
				a - r * .22,
				r * .11,
				_ === "sparkle" ? s.deep : u
			],
			[
				"dot",
				n - r * .22,
				i - r * .13,
				r * .04,
				u
			]
		], h = (e, t, n, r) => e === "heart" ? f(t, n, r) : e === "star" ? p(t, n, r, .55) : e === "dot" ? "" : d(t, n, r), g = "<g class=\"moe-logo__deco\" stroke-linejoin=\"round\" aria-hidden=\"true\">";
		m.forEach(([e, t, n, i, a], s) => {
			let c = h(e, t, n, i), d = `style="--i:${s}"`;
			g += c ? `<g ${d}><path d="${c}" fill="${u}" stroke="${u}" stroke-width="${o(r * .12)}"/><path d="${c}" fill="${a}" stroke="${l}" stroke-width="${o(r * .04)}"/></g>` : `<circle ${d} cx="${o(t)}" cy="${o(n)}" r="${o(i)}" fill="${a}" stroke="${l}" stroke-width="${o(r * .03)}"/>`;
		}), $ += g + "</g>";
	}
	if (y) {
		let e = X - W / 2;
		$ += `<g class="moe-logo__sub"><rect x="${o(e)}" y="${o(K)}" width="${o(W)}" height="${o(G)}" rx="${o(G / 2)}" fill="${l}" stroke="${u}" stroke-width="${o(q)}"/><circle cx="${o(e + U * .6)}" cy="${o(K + G / 2)}" r="${o(U * .13)}" fill="${N[0].base}"/><circle cx="${o(e + W - U * .6)}" cy="${o(K + G / 2)}" r="${o(U * .13)}" fill="${N[0].base}"/><text class="moe-logo__subtext" x="${o(X)}" y="${o(K + G / 2 + U * .36)}" font-family="${a(h)}" font-size="${o(U)}" ${C} text-anchor="middle" fill="${u}">${a(y)}</text></g>`;
	}
	let fe = n.label ?? (y ? `${t} — ${y}` : t);
	return {
		svg: `<svg xmlns="http://www.w3.org/2000/svg" width="${o(J)}" height="${o(ce)}" viewBox="0 0 ${o(J)} ${o(ce)}" role="img" aria-label="${a(fe)}" class="moe-logo__svg"><title>${a(fe)}</title>${ee(n.fontCss)}<defs>${Z}</defs>${$}</svg>`,
		layout: {
			width: J,
			height: ce,
			fontSize: r
		}
	};
}
// src/svg/neko.ts
var R = [
	"happy",
	"wink",
	"sleepy",
	"surprised",
	"love",
	"cry",
	"smug",
	"angry"
], z = "M96 101C111 103 117 92 116 81C115.5 74 110 72 107.5 76", B = {
	w: "M52.5 79Q56.25 84.5 60 79Q63.75 84.5 67.5 79",
	smile: "M52 78Q60 92 68 78Z",
	wail: "M51 88Q60 72 69 88Z",
	pout: "M54 85Q60 79 66 85",
	smirk: "M52 80Q56 84 59.5 80.5Q64 85 70 76"
};
function V(e, t, n, r = 5) {
	return `<ellipse cx="${o(e)}" cy="${o(t)}" rx="${o(r * .86)}" ry="${o(r)}" fill="${n.ink}"/><circle cx="${o(e - r * .3)}" cy="${o(t - r * .38)}" r="${o(r * .36)}" fill="${n.paper}"/>`;
}
function H(e, t, n = 4) {
	return `<path d="${e}" fill="none" stroke="${t}" stroke-width="${n}" stroke-linecap="round" stroke-linejoin="round"/>`;
}
function U(e, t) {
	let n = (e) => `<path d="${e}" fill="${t.tone.deep}" stroke="${t.ink}" stroke-width="3.5" stroke-linejoin="round"/>`;
	switch (e) {
		case "wink": return {
			eyes: V(44, 70, t, 5.5) + H("M70 72Q76 63 82 72", t.ink),
			mouth: `<path d="M56.5 81Q60 90 63.5 81Z" fill="${t.tone.deep}" stroke="${t.ink}" stroke-width="2.5" stroke-linejoin="round"/>` + H(B.w, t.ink, 3.5),
			deco: `<path d="${d(97, 50, 8)}" fill="${t.paper}" stroke="${t.ink}" stroke-width="2.5" stroke-linejoin="round"/><path d="${d(106, 36, 4.5)}" fill="${t.tone.base}" stroke="${t.ink}" stroke-width="2" stroke-linejoin="round"/>`,
			blush: .7
		};
		case "sleepy": return {
			eyes: H("M38 70Q44 75.5 50 70", t.ink) + H("M70 70Q76 75.5 82 70", t.ink),
			mouth: H("M55.5 80Q57.75 83 60 80Q62.25 83 64.5 80", t.ink, 3.2) + `<circle cx="70" cy="80" r="5.5" fill="${t.paper}" fill-opacity=".75" stroke="${t.tear}" stroke-width="2"/><circle cx="68.4" cy="78.4" r="1.4" fill="${t.paper}"/>`,
			deco: H("M96 22H105L96 31H105", t.ink, 3.4) + H("M108 6H114L108 12H114", t.ink, 2.8),
			blush: .55
		};
		case "surprised": return {
			eyes: V(44, 69, t, 7.5) + V(76, 69, t, 7.5) + `<circle cx="46.5" cy="72" r="1.3" fill="${t.paper}"/><circle cx="78.5" cy="72" r="1.3" fill="${t.paper}"/>`,
			mouth: `<ellipse cx="60" cy="84" rx="3.6" ry="4.4" fill="${t.tone.deep}" stroke="${t.ink}" stroke-width="3"/>`,
			deco: H("M8 34L14 39M5 46L13 47M112 34L106 39M115 46L107 47", t.ink, 3) + `<path d="M101 56Q105 62 101 65Q97 62 101 56Z" fill="${t.tear}" stroke="${t.ink}" stroke-width="2" stroke-linejoin="round"/>`,
			blush: .45
		};
		case "love": return {
			eyes: `<g fill="${t.tone.deep}" stroke="${t.ink}" stroke-width="2.8" stroke-linejoin="round"><path d="${f(44, 70, 7.5)}"/><path d="${f(76, 70, 7.5)}"/></g><circle cx="41" cy="67" r="1.6" fill="${t.paper}"/><circle cx="73" cy="67" r="1.6" fill="${t.paper}"/>`,
			mouth: n(B.smile),
			deco: `<g fill="${t.tone.deep}" stroke="${t.ink}" stroke-width="2.4" stroke-linejoin="round"><path d="${f(98, 24, 8)}"/><path d="${f(109, 41, 4.8)}"/><path d="${f(14, 30, 4.5)}"/></g>`,
			blush: .85
		};
		case "cry": return {
			eyes: H("M38 64L49 70L38 76", t.ink) + H("M82 64L71 70L82 76", t.ink) + `<g fill="none" stroke="${t.tear}" stroke-width="5.5" stroke-linecap="round" opacity=".9"><path d="M43 78Q40 88 42 98"/><path d="M77 78Q80 88 78 98"/></g>`,
			mouth: n(B.wail),
			deco: `<g fill="${t.tear}" stroke="${t.ink}" stroke-width="2" stroke-linejoin="round"><path d="M20 50Q12 54 13 60Q19 61 20 50Z"/><path d="M100 50Q108 54 107 60Q101 61 100 50Z"/></g>`,
			blush: .6
		};
		case "smug": return {
			eyes: `<g fill="${t.ink}"><path d="M37.5 69A6.5 6.5 0 0 0 50.5 69Z"/><path d="M69.5 69A6.5 6.5 0 0 0 82.5 69Z"/></g>` + H("M36 68H52M68 68H84", t.ink, 4) + H("M37 59Q44 56 50 60M70 61L83 61", t.ink, 3),
			mouth: H(B.smirk, t.ink, 3.5),
			deco: `<path d="${d(100, 30, 7)}" fill="${t.paper}" stroke="${t.ink}" stroke-width="2.4" stroke-linejoin="round"/>`,
			blush: .6
		};
		case "angry": return {
			eyes: V(45, 71, t, 4.6) + V(75, 71, t, 4.6) + H("M36 59L50 65M84 59L70 65", t.ink, 4),
			mouth: H(B.pout, t.ink, 3.5),
			deco: H("M89 27Q94 27 94 22M107 27Q102 27 102 22M89 33Q94 33 94 38M107 33Q102 33 102 38", t.anger, 4),
			blush: 1
		};
		default: return {
			eyes: H("M38 72Q44 63 50 72", t.ink) + H("M70 72Q76 63 82 72", t.ink),
			mouth: n(B.smile),
			deco: "",
			blush: .75
		};
	}
}
function W(e, t) {
	let n = U(R.includes(e) ? e : "happy", t);
	return `<ellipse cx="60" cy="111" rx="42" ry="5" fill="${t.ink}" opacity=".16"/><g class="moe-neko__tail">${H(z, t.ink, 11)}${H(z, t.tone.base, 4.5)}</g><g fill="${t.tone.base}" stroke="${t.ink}" stroke-width="5" stroke-linejoin="round"><path d="M21 60L25 15L57 34Z"/><path d="M99 60L95 15L63 34Z"/></g><path d="M28 50L30.5 25L47 35Z M92 50L89.5 25L73 35Z" fill="${t.tone.deep}" stroke="${t.tone.deep}" stroke-width="3" stroke-linejoin="round" opacity=".55"/><g fill="${t.tone.base}" stroke="${t.ink}" stroke-width="5" stroke-linejoin="round"><path d="M60 28C94 28 111 50 111 77C111 101 93 108 60 108C27 108 9 101 9 77C9 50 26 28 60 28Z"/></g><ellipse cx="60" cy="99" rx="26" ry="8" fill="${t.paper}" opacity=".45"/><ellipse cx="34" cy="46" rx="8" ry="4.2" transform="rotate(-38 34 46)" fill="${t.paper}" opacity=".9"/><circle cx="45" cy="38" r="2.4" fill="${t.paper}" opacity=".9"/><g fill="${t.paper}" stroke="${t.ink}" stroke-width="3.5"><ellipse cx="45" cy="106" rx="9" ry="5.5"/><ellipse cx="75" cy="106" rx="9" ry="5.5"/></g>` + H("M42.5 103.5V106M47.5 103.5V106M72.5 103.5V106M77.5 103.5V106", t.ink, 2) + `<g fill="${t.tone.deep}" opacity="${o(n.blush * .6)}"><ellipse cx="31" cy="83" rx="7.5" ry="4.5"/><ellipse cx="89" cy="83" rx="7.5" ry="4.5"/></g>` + H("M13 76L23 78M14 86L23 84M107 76L97 78M106 86L97 84", t.ink, 2.4) + `<g class="moe-neko__eyes">${n.eyes}</g><g class="moe-neko__mouth">${n.mouth}</g>` + (n.deco ? `<g class="moe-neko__deco">${n.deco}</g>` : "");
}
function G(t = {}) {
	return {
		tone: w(i(t.tone, "sakura")),
		ink: a(t.ink ?? "#5b3a5e"),
		paper: a(t.paper ?? "#fff"),
		tear: a(t.tear ?? e.sora.base),
		anger: a(t.anger ?? "#ff4f6d")
	};
}
function K(e = {}) {
	let t = R.includes(e.mood ?? "") ? e.mood : "happy", n = e.size ?? 96, r = e.label ?? `neko (${t})`, i = r ? `role="img" aria-label="${a(r)}"` : "aria-hidden=\"true\"";
	return `<svg xmlns="http://www.w3.org/2000/svg" width="${o(n)}" height="${o(n)}" viewBox="-2 -2 124 124" ${i} class="moe-neko__svg" data-mood="${t}">` + (r ? `<title>${a(r)}</title>` : "") + W(t, G(e)) + "</svg>";
}
// src/svg/status.ts
var q = {
	200: {
		mood: "happy",
		title: "Everything is okay!",
		jp: "ぜんぶ順調だよ"
	},
	201: {
		mood: "love",
		title: "Made with love!",
		jp: "できたよ！"
	},
	204: {
		mood: "wink",
		title: "Nothing here, and that's okay",
		jp: "なにもないよ"
	},
	301: {
		mood: "wink",
		title: "This page moved house",
		jp: "おひっこししたよ"
	},
	302: {
		mood: "wink",
		title: "Be right back, over there!",
		jp: "あっちにいるよ"
	},
	304: {
		mood: "sleepy",
		title: "Nothing changed~",
		jp: "かわってないよ"
	},
	400: {
		mood: "surprised",
		title: "That request looks funny…",
		jp: "リクエストがへんだよ"
	},
	401: {
		mood: "smug",
		title: "Who goes there? Please log in",
		jp: "ログインしてね"
	},
	403: {
		mood: "angry",
		title: "No entry, nya!",
		jp: "ここは入っちゃダメ"
	},
	404: {
		mood: "cry",
		title: "This page wandered off…",
		jp: "ページが見つからないよ"
	},
	405: {
		mood: "angry",
		title: "That's not allowed, nya",
		jp: "そのやりかたはダメ"
	},
	408: {
		mood: "sleepy",
		title: "Waited too long… zzz",
		jp: "まちくたびれた"
	},
	410: {
		mood: "cry",
		title: "Gone for good",
		jp: "もういないよ"
	},
	418: {
		mood: "love",
		title: "I'm a little teapot ♡",
		jp: "わたしはティーポット"
	},
	429: {
		mood: "surprised",
		title: "Too fast! Take a breather",
		jp: "ちょっと休憩しよ"
	},
	500: {
		mood: "surprised",
		title: "Something broke inside!",
		jp: "サーバーがこわれちゃった"
	},
	502: {
		mood: "cry",
		title: "Bad gateway, bad!",
		jp: "つながらないよ"
	},
	503: {
		mood: "sleepy",
		title: "Taking a little nap",
		jp: "おやすみ中…"
	},
	504: {
		mood: "sleepy",
		title: "The server dozed off",
		jp: "まってもこない…"
	}
}, J = {
	1: {
		mood: "happy",
		title: "Hold on a moment…",
		jp: "ちょっとまってね",
		tone: "sora"
	},
	2: {
		mood: "happy",
		title: "All good!",
		jp: "だいじょうぶ",
		tone: "mint"
	},
	3: {
		mood: "wink",
		title: "Over this way!",
		jp: "こっちだよ",
		tone: "sora"
	},
	4: {
		mood: "cry",
		title: "Oops, something went wrong",
		jp: "あれれ？",
		tone: "sakura"
	},
	5: {
		mood: "surprised",
		title: "The server tripped over",
		jp: "サーバーがころんだ",
		tone: "lavender"
	}
};
function Y(e) {
	let t = Math.floor(Number(e)) || 0, n = J[Math.floor(t / 100)] ?? J[4], r = q[t];
	return r ? {
		...r,
		tone: n.tone
	} : n;
}
function X(e, t = {}) {
	let n = String(e).replace(/\D/g, "").slice(0, 4) || "0", r = Y(n), l = w(i(t.tone, r.tone)), u = a(t.ink ?? "#5b3a5e"), f = a(t.paper ?? "#fff"), p = a(t.text ?? u), m = t.fontFamily ?? "'Mochiy Pop One', 'M PLUS Rounded 1c', 'Arial Rounded MT Bold', 'Hiragino Maru Gothic ProN', 'Varela Round', system-ui, sans-serif", h = t.title ?? r.title, g = t.message ?? r.jp, _ = t.mood ?? r.mood, v = s(c("status" + n)), b = 80 * n.length, x = Math.max(480, S(h) * 26 + 64, b + 120), T = (x - b) / 2 + 40, E = "";
	for (let e = 0; e < n.length; e++) {
		let t = T + e * 80, r = n[e], i = e % 2 ? 4 : -4;
		E += y(r, t, 180 + i + 6, 112, [[u, 24]]).replace("<g ", "<g opacity=\".18\" "), E += y(r, t, 180 + i, 112, [
			[f, 26],
			[u, 15],
			[l.base, 8]
		], f);
	}
	let D = "";
	[
		[
			T - 68,
			134,
			13
		],
		[
			T - 56,
			208,
			7
		],
		[
			T + 80 * (n.length - .2),
			128,
			9
		],
		[
			T + 80 * (n.length - .35),
			220,
			12
		]
	].forEach(([e, t, n], r) => {
		let i = d(e + (v() - .5) * 10, t, n);
		D += `<path d="${i}" fill="${r % 2 ? l.base : f}" stroke="${u}" stroke-width="2.5" stroke-linejoin="round"/>`;
	});
	let O = 1.12, k = `<g class="moe-status__neko" transform="translate(${o(x / 2 - 60 * O)} ${o(17.519999999999982)}) scale(${O})">${W(_, G({
		tone: i(t.tone, r.tone),
		ink: t.ink,
		paper: t.paper,
		tear: t.tear,
		anger: t.anger
	}))}</g>`, A = S(g) * 15 + 33, j = 340.5, te = `<text x="${o(x / 2)}" y="${o(282)}" font-family="${a(m)}" font-size="26" ${C} text-anchor="middle" fill="${p}" class="moe-status__title">${a(h)}</text>` + (g ? `<g class="moe-status__msg"><rect x="${o(x / 2 - A / 2)}" y="${o(298)}" width="${o(A)}" height="${o(28.5)}" rx="${o(14.25)}" fill="${l.soft}" stroke="${u}" stroke-width="2.5"/><text x="${o(x / 2)}" y="${o(317.8)}" font-family="${a(m)}" font-size="15" ${C} text-anchor="middle" fill="${p}">${a(g)}</text></g>` : ""), M = t.background ? `<rect x="1.5" y="1.5" width="${o(x - 3)}" height="${o(337.5)}" rx="28" fill="${a(t.background)}" stroke="${u}" stroke-width="3"/>` : "", N = t.label ?? `${n} — ${h}`, P = t.width ?? x;
	return `<svg xmlns="http://www.w3.org/2000/svg" width="${o(P)}" height="${o(j * P / x)}" viewBox="0 0 ${o(x)} ${o(j)}" role="img" aria-label="${a(N)}" class="moe-status__svg" data-code="${n}"><title>${a(N)}</title>${ee(t.fontCss)}${M}${D}<g class="moe-status__code">${E}</g>${k}${te}</svg>`;
}
export { r as A, f as C, p as D, d as E, i as M, t as N, m as O, e as P, c as S, s as T, v as _, R as a, S as b, P as c, M as d, T as f, x as g, h, G as i, n as j, u as k, L as l, g as m, Y as n, K as o, N as p, W as r, F as s, X as t, I as u, y as v, o as w, a as x, _ as y };
