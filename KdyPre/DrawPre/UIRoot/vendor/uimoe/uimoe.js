import { A as e, C as t, D as n, E as r, M as i, N as a, O as o, P as s, S as c, T as l, _ as u, a as d, b as f, c as p, d as m, f as h, g, h as _, i as v, j as y, k as b, l as x, m as ee, n as S, o as C, p as w, r as te, s as T, t as E, u as D, v as O, w as k, x as ne, y as re } from "./svg-B8uUaKcr.js";
// src/elements/base.ts
var ie = typeof HTMLElement > "u" ? class {} : HTMLElement, A = class extends ie {
	#e = !1;
	uid = b("moe-");
	connectedCallback() {
		this.render();
	}
	attributeChangedCallback(e, t, n) {
		t !== n && this.isConnected && this.schedule();
	}
	schedule() {
		this.#e || (this.#e = !0, queueMicrotask(() => {
			this.#e = !1, this.isConnected && this.render();
		}));
	}
	str(e, t = "") {
		return this.getAttribute(e) ?? t;
	}
	num(e, t) {
		let n = this.getAttribute(e);
		if (n === null || n.trim() === "") return t;
		let r = Number(n);
		return Number.isFinite(r) ? r : t;
	}
	flag(e) {
		let t = this.getAttribute(e);
		return t !== null && t !== "false";
	}
};
function j(e, t) {
	for (let [n, r] of Object.entries(t)) {
		let t = n.replace(/[A-Z]/g, (e) => "-" + e.toLowerCase());
		Object.defineProperty(e.prototype, n, {
			configurable: !0,
			enumerable: !0,
			get() {
				let e = this.getAttribute(t);
				return r === "boolean" ? e !== null && e !== "false" : r === "number" ? e === null || e === "" ? null : Number(e) : e;
			},
			set(e) {
				r === "boolean" ? this.toggleAttribute(t, !!e) : e == null ? this.removeAttribute(t) : this.setAttribute(t, String(e));
			}
		});
	}
}
var ae = {
	success: "mint",
	warning: "lemon",
	info: "sora"
};
function M(e) {
	let t = e ? ae[e] ?? e : "";
	return t ? t in s ? {
		base: `var(--moe-${t})`,
		deep: `var(--moe-${t}-deep)`,
		soft: `var(--moe-${t}-soft)`
	} : t === "danger" ? {
		base: "var(--moe-danger)",
		deep: "color-mix(in srgb, var(--moe-danger) 80%, var(--moe-outline))",
		soft: "color-mix(in srgb, var(--moe-danger) 22%, var(--moe-surface))"
	} : {
		base: t,
		deep: t,
		soft: t
	} : {
		base: "var(--moe-primary)",
		deep: "var(--moe-primary-strong)",
		soft: "var(--moe-primary-soft)"
	};
}
var N = "var(--moe-outline)", P = "#fff";
function F() {
	return typeof matchMedia < "u" && matchMedia("(prefers-reduced-motion: reduce)").matches;
}
// src/elements/counter.ts
var I = /* @__PURE__ */ new Map(), L = [
	"sakura",
	"peach",
	"lemon",
	"mint",
	"sora",
	"lavender"
];
function R(e) {
	return {
		...e,
		soft: `color-mix(in srgb, ${e.base} 24%, #fff)`
	};
}
function z(e) {
	let t = I.get(e);
	if (t !== void 0) return t;
	let n = 0;
	try {
		n = (parseInt(localStorage.getItem(e) ?? "0", 10) || 0) + 1, localStorage.setItem(e, String(n));
	} catch {
		n = 1;
	}
	return I.set(e, n), n;
}
var B = class extends A {
	static observedAttributes = [
		"value",
		"theme",
		"pad",
		"tone",
		"size",
		"animate",
		"storage-key",
		"label"
	];
	#e = null;
	#t = 0;
	#n = null;
	#r = !1;
	get count() {
		let e = this.getAttribute("storage-key");
		return e ? z(e) : Number(m(this.getAttribute("value") ?? "0")) || 0;
	}
	connectedCallback() {
		this.flag("animate") && !this.#r && !F() && (this.#n = 0, this.#i()), super.connectedCallback();
	}
	disconnectedCallback() {
		this.#e?.disconnect(), this.#e = null, cancelAnimationFrame(this.#t), this.#t = 0, this.#r || (this.#n = null);
	}
	attributeChangedCallback(e, t, n) {
		t !== n && this.isConnected && ((e === "value" || e === "storage-key") && this.flag("animate") && this.#r && !F() ? this.#a(this.#n ?? 0, this.count) : super.attributeChangedCallback(e, t, n));
	}
	#i() {
		typeof IntersectionObserver > "u" ? this.#n = null : (this.#e?.disconnect(), this.#e = new IntersectionObserver((e) => {
			e.some((e) => e.isIntersecting) && (this.#e?.disconnect(), this.#e = null, this.#r = !0, this.#a(0, this.count));
		}), this.#e.observe(this));
	}
	#a(e, t) {
		cancelAnimationFrame(this.#t);
		let n = performance.now(), r = Math.min(1400, 500 + String(t).length * 120), i = (a) => {
			let o = Math.min(1, (a - n) / r), s = 1 - (1 - o) ** 3;
			this.#n = Math.round(e + (t - e) * s), this.render(), this.#t = o < 1 ? requestAnimationFrame(i) : 0;
		};
		this.#t = requestAnimationFrame(i);
	}
	render() {
		let e = this.count, t = this.str("theme", "mochi"), n = this.getAttribute("tone"), r = t === "rainbow" && !n;
		this.innerHTML = w(this.#n ?? e, {
			theme: t,
			pad: this.#n === null ? this.num("pad", 0) : Math.max(this.num("pad", 0), String(e).length),
			size: this.num("size", 48),
			tone: r ? void 0 : R(M(n)),
			tones: r ? L.map((e) => R(M(e))) : void 0,
			ink: N,
			paper: P,
			idPrefix: this.uid,
			label: this.getAttribute("label") ?? String(e)
		});
	}
};
j(B, {
	value: "string",
	theme: "string",
	pad: "number",
	tone: "string",
	size: "number",
	storageKey: "string",
	label: "string"
});
// src/elements/logo.ts
var V = [
	"sakura",
	"peach",
	"lemon",
	"mint",
	"sora",
	"lavender"
], H = class extends A {
	static observedAttributes = [
		"text",
		"sub",
		"tone",
		"deco",
		"bounce",
		"rainbow",
		"size",
		"label"
	];
	#e = null;
	#t = null;
	#n = "";
	get #r() {
		return this.#e === null && (this.#e = (this.textContent ?? "").trim()), this.getAttribute("text") ?? this.#e;
	}
	render() {
		let e = this.#r, t = this.getAttribute("sub") ?? "", n = this.num("size", 64), r = `${n}|${e}|${t}`, i = this.#t?.key === r ? this.#t : null, a = this.flag("rainbow"), { svg: o, layout: s } = x(e, {
			sub: t,
			fontSize: n,
			tone: M(this.getAttribute("tone")),
			rainbow: a,
			tones: a ? V.map((e) => M(e)) : void 0,
			deco: this.str("deco", "sparkle"),
			bounce: this.flag("bounce"),
			ink: N,
			paper: P,
			idPrefix: this.uid,
			advances: i?.advances,
			subWidth: i?.subWidth,
			label: this.getAttribute("label") ?? void 0
		});
		this.innerHTML = o, i ? this.#a(s.width, s.height, n) : this.#i(r, n, e);
	}
	#i(e, t, n) {
		if (this.#n === e || typeof document > "u" || !document.fonts) return;
		this.#n = e;
		let r = document.fonts;
		Promise.all([r.load(`${t}px "Mochiy Pop One"`, n || "a").catch(() => []), r.ready]).then(() => {
			if (!this.isConnected || this.#n !== e) return;
			this.#n = "";
			let r = this.querySelector("svg");
			if (!r) return;
			let i = Array.from(n).map((e) => g(e) * t);
			r.querySelectorAll(".moe-logo__letters text[data-moe-i]").forEach((e) => {
				let t = Number(e.dataset.moeI), n = e.getComputedTextLength();
				n > 0 && t < i.length && (i[t] = n);
			});
			let a = r.querySelector(".moe-logo__subtext"), o = a && a.getComputedTextLength() || void 0;
			this.#t = {
				key: e,
				advances: i,
				subWidth: o
			}, this.render();
		}).catch(() => {
			this.#n = "";
		});
	}
	#a(e, t, n) {
		let r = this.querySelector("svg"), i = r?.querySelector(".moe-logo__letters");
		if (!r || !i || typeof i.getBBox != "function") return;
		let a;
		try {
			a = i.getBBox();
		} catch {
			return;
		}
		let o = n * .2, s = Math.min(0, a.x - o), c = Math.max(e, a.x + a.width + o);
		(s < 0 || c > e) && (r.setAttribute("viewBox", `${s} 0 ${c - s} ${t}`), r.setAttribute("width", String(c - s)));
	}
};
j(H, {
	text: "string",
	sub: "string",
	tone: "string",
	deco: "string",
	bounce: "boolean",
	rainbow: "boolean",
	size: "number",
	label: "string"
});
// src/elements/neko.ts
var U = class extends A {
	static observedAttributes = [
		"mood",
		"tone",
		"size",
		"label"
	];
	render() {
		this.innerHTML = C({
			mood: this.str("mood", "happy"),
			tone: M(this.getAttribute("tone")),
			size: this.num("size", 96),
			ink: N,
			paper: P,
			tear: "var(--moe-sora)",
			anger: "var(--moe-danger)",
			label: this.getAttribute("label") ?? void 0
		});
	}
};
j(U, {
	mood: "string",
	tone: "string",
	size: "number",
	label: "string"
});
// src/elements/status.ts
var W = class extends A {
	static observedAttributes = [
		"code",
		"tone",
		"heading",
		"message",
		"mood",
		"width",
		"label"
	];
	render() {
		let e = this.str("code", "404"), t = this.getAttribute("tone") ?? S(e).tone;
		this.innerHTML = E(e, {
			tone: M(t),
			title: this.getAttribute("heading") ?? void 0,
			message: this.getAttribute("message") ?? void 0,
			mood: this.getAttribute("mood") ?? void 0,
			width: this.num("width", 480),
			ink: N,
			text: "var(--moe-text)",
			paper: P,
			tear: "var(--moe-sora)",
			anger: "var(--moe-danger)",
			label: this.getAttribute("label") ?? void 0
		});
	}
};
j(W, {
	code: "number",
	tone: "string",
	heading: "string",
	message: "string",
	mood: "string",
	width: "number",
	label: "string"
});
// src/elements/sparkles.ts
var G = {
	sparkle: r(0, 0, 11),
	heart: t(0, 0, 10),
	star: n(0, 0, 11, .5)
}, K = class extends A {
	static observedAttributes = [
		"count",
		"tone",
		"shape",
		"seed"
	];
	disconnectedCallback() {
		this.querySelector(":scope > .moe-sparkles__layer")?.remove();
	}
	render() {
		this.querySelector(":scope > .moe-sparkles__layer")?.remove();
		let e = Math.max(0, Math.min(24, Math.round(this.num("count", 6)))), t = this.str("shape", "sparkle"), n = l(this.num("seed", c(this.textContent ?? "") + e)), r = this.getAttribute("tone"), i = r ? [
			M(r).base,
			"#fff",
			M(r).deep
		] : [
			"var(--moe-primary)",
			"var(--moe-lemon)",
			"#fff",
			"var(--moe-sora)"
		], a = t === "mix" ? [
			"sparkle",
			"heart",
			"star"
		] : [G[t] ? t : "sparkle"], o = document.createElement("span");
		o.className = "moe-sparkles__layer", o.setAttribute("aria-hidden", "true");
		let s = "";
		for (let t = 0; t < e; t++) {
			let r = (t + n() * .6) / e, o = Math.floor(r * 4), c = r * 4 % 1, l = -6 + n() * 14, [u, d] = o === 0 ? [c * 100, -l] : o === 1 ? [100 + l, c * 100] : o === 2 ? [100 - c * 100, 100 + l] : [-l, 100 - c * 100], f = 13 + n() * 13, p = G[a[t % a.length]];
			s += `<svg class="moe-sparkles__s" viewBox="-14 -14 28 28" style="left:${u.toFixed(1)}%;top:${d.toFixed(1)}%;--s:${f.toFixed(0)}px;--d:${(n() * 2.4).toFixed(2)}s;--t:${(1.6 + n() * 1.6).toFixed(2)}s"><path d="${p}" fill="${i[t % i.length]}" stroke="var(--moe-outline)" stroke-width="2.2" stroke-linejoin="round"/></svg>`;
		}
		o.innerHTML = s, this.appendChild(o);
	}
};
j(K, {
	count: "number",
	tone: "string",
	shape: "string",
	seed: "number"
});
// src/fx/kaomoji.ts
var q = {
	happy: [
		"(◕‿◕✿)",
		"(＾▽＾)",
		"(๑˃ᴗ˂)ﻭ",
		"٩(◕‿◕｡)۶",
		"(*^ω^*)",
		"(｡◕‿◕｡)",
		"ヽ(・∀・)ﾉ",
		"(⌒▽⌒)☆"
	],
	love: [
		"(♡˙︶˙♡)",
		"(´∀｀)♡",
		"(っ˘з(˘⌣˘ )",
		"(◍•ᴗ•◍)❤",
		"♡(ӦｖӦ｡)",
		"(ɔˆ ³(ˆ⌣ˆc)",
		"(｡♡‿♡｡)",
		"( ˘ ³˘)♥"
	],
	wink: [
		"(｡•̀ᴗ-)✧",
		"(^_-)☆",
		"(・ω<)",
		"(๑˃̵ᴗ˂̵)و",
		"(>ω^)",
		"(^_~)",
		"( ˘͈ ᵕ ˘͈♡)",
		"(￣▽￣)ノ"
	],
	sleepy: [
		"(－_－) zzZ",
		"(∪｡∪)｡｡｡zzz",
		"(=_=)",
		"(ᴗ˳ᴗ)",
		"(－ω－) zzZ",
		"(｡-ω-)zzz",
		"( ˘ω˘ )ｽﾔｧ…",
		"(¦3[▓▓]"
	],
	surprised: [
		"(⊙_⊙)",
		"(°ロ°) !",
		"Σ(°△°|||)",
		"(O_O;)",
		"(・□・;)",
		"(ﾟДﾟ;)",
		"(*ﾟﾛﾟ)",
		"w(°ｏ°)w"
	],
	cry: [
		"(╥﹏╥)",
		"(っ˘̩╭╮˘̩)っ",
		"(｡•́︿•̀｡)",
		"(ಥ﹏ಥ)",
		"(T_T)",
		"(；へ：)",
		"｡ﾟ(ﾟ´Д｀ﾟ)ﾟ｡",
		"(´；ω；`)"
	],
	smug: [
		"(￣ω￣)",
		"( ̄ー ̄)",
		"(¬‿¬)",
		"(￣▽￣)",
		"( ͡° ᴗ ͡°)",
		"(ㆆ_ㆆ)",
		"(・`ω´・)",
		"(￢‿￢ )"
	],
	angry: [
		"(╬ Ò﹏Ó)",
		"(｀Д´)",
		"(ꐦ°᷄д°᷅)",
		"(＃`Д´)",
		"(・`ω´・)",
		"ヽ(`⌒´メ)ノ",
		"(눈_눈)",
		"(¬_¬\")"
	],
	shy: [
		"(⁄ ⁄•⁄ω⁄•⁄ ⁄)",
		"(〃▽〃)",
		"(*/ω＼*)",
		"(//▽//)",
		"(〃ω〃)",
		"(⁄ ⁄>⁄ ▽ ⁄<⁄ ⁄)",
		"(｡>﹏<｡)",
		"(*ﾉωﾉ)"
	],
	cat: [
		"(=^･ω･^=)",
		"(=①ω①=)",
		"ฅ^•ﻌ•^ฅ",
		"(=ↀωↀ=)",
		"(^・ω・^ )",
		"(=^‥^=)",
		"ฅ(^◕ᴥ◕^)ฅ",
		"(ΦωΦ)"
	],
	excited: [
		"☆*:.｡.o(≧▽≦)o.｡.:*☆",
		"(ﾉ◕ヮ◕)ﾉ*:･ﾟ✧",
		"(☆▽☆)",
		"＼(≧▽≦)／",
		"(๑•̀ㅂ•́)و✧",
		"o(≧▽≦)o",
		"(ﾉ´ヮ`)ﾉ*: ･ﾟ",
		"٩(ˊᗜˋ*)و"
	]
}, oe = Object.keys(q);
function J(e = "happy", t) {
	let n = q[e] ?? q.happy;
	return n[t === void 0 ? Math.floor(Math.random() * n.length) : Math.abs(Math.floor(t)) % n.length];
}
// src/elements/kaomoji.ts
var Y = class extends A {
	static observedAttributes = ["mood", "seed"];
	#e = () => {
		if (!this.flag("reroll")) return;
		let e = this.textContent;
		for (let t = 0; t < 6 && this.textContent === e; t++) this.textContent = J(this.str("mood", "happy"));
	};
	connectedCallback() {
		this.addEventListener("click", this.#e), super.connectedCallback();
	}
	disconnectedCallback() {
		this.removeEventListener("click", this.#e);
	}
	render() {
		let e = this.str("mood", "happy"), t = this.getAttribute("seed");
		this.textContent = J(e, t === null ? void 0 : Number(t) || 0), this.setAttribute("role", "img"), (!this.hasAttribute("aria-label") || this.dataset.moeAutoLabel) && (this.setAttribute("aria-label", `${e} kaomoji`), this.dataset.moeAutoLabel = "1");
	}
};
j(Y, {
	mood: "string",
	seed: "number",
	reroll: "boolean"
});
// src/elements/index.ts
var X = {
	"moe-counter": B,
	"moe-logo": H,
	"moe-neko": U,
	"moe-status": W,
	"moe-sparkles": K,
	"moe-kaomoji": Y
};
function Z(e = typeof customElements > "u" ? void 0 : customElements) {
	if (e) for (let [t, n] of Object.entries(X)) e.get(t) || e.define(t, n);
}
typeof customElements < "u" && Z();
// src/fx/toast.ts
var se = 5, ce = {
	success: "✿",
	warning: "!",
	danger: "×",
	info: "i"
};
function le(e) {
	let t = document.querySelector(`.moe-toaster[data-pos="${e}"]`);
	return t || (t = document.createElement("div"), t.className = "moe-toaster", t.dataset.pos = e, t.setAttribute("role", "region"), t.setAttribute("aria-label", "Notifications"), document.body.appendChild(t)), t;
}
function ue(e, t = {}) {
	if (typeof document > "u" || !document.body) return {
		el: null,
		close() {}
	};
	let n = t.position ?? "bottom", r = le(n), i = document.createElement("div");
	i.className = "moe-toast", t.tone && /^[a-z-]+$/.test(t.tone) && i.classList.add(`moe-tone-${t.tone}`), i.setAttribute("role", t.tone === "danger" ? "alert" : "status");
	let a = t.icon ?? ce[t.tone ?? ""] ?? "♡";
	if (a) {
		let e = document.createElement("span");
		e.className = "moe-toast__icon", e.setAttribute("aria-hidden", "true"), e.textContent = a, i.appendChild(e);
	}
	let o = document.createElement("div");
	o.className = "moe-toast__msg", typeof e == "string" ? o.textContent = e : o.appendChild(e), i.appendChild(o);
	let s, c = !1, l = () => {
		if (c) return;
		c = !0, clearTimeout(s), i.classList.add("is-leaving");
		let e = () => {
			i.remove(), r.childElementCount || r.remove();
		};
		i.addEventListener("animationend", e, { once: !0 }), setTimeout(e, 450);
	};
	if (t.dismissible ?? !0) {
		let e = document.createElement("button");
		e.type = "button", e.className = "moe-toast__close", e.setAttribute("aria-label", "Dismiss"), e.textContent = "×", e.addEventListener("click", l), i.appendChild(e);
	}
	let u = t.duration ?? 3200, d = () => {
		u > 0 && !c && (s = setTimeout(l, u));
	};
	i.addEventListener("mouseenter", () => clearTimeout(s)), i.addEventListener("mouseleave", d), i.addEventListener("focusin", () => clearTimeout(s)), i.addEventListener("focusout", d), n.startsWith("top") ? r.prepend(i) : r.appendChild(i);
	let f = r.querySelectorAll(".moe-toast:not(.is-leaving)");
	if (f.length > se) {
		let e = n.startsWith("top") ? f[f.length - 1] : f[0];
		e?.classList.add("is-leaving"), setTimeout(() => e?.remove(), 450);
	}
	return d(), {
		el: i,
		close: l
	};
}
// src/fx/burst.ts
var de = {
	heart: t(0, 0, 10),
	star: n(0, 0, 11, .5),
	sparkle: r(0, 0, 11),
	circle: "M0 -7A7 7 0 1 1 0 7A7 7 0 1 1 0 -7Z"
};
function Q(e) {
	if (typeof Element < "u" && e instanceof Element) {
		let t = e.getBoundingClientRect();
		return {
			x: t.left + t.width / 2,
			y: t.top + t.height / 2
		};
	}
	if ("clientX" in e) return e.clientX === 0 && e.clientY === 0 && e.target && typeof Element < "u" && e.target instanceof Element ? Q(e.target) : {
		x: e.clientX,
		y: e.clientY
	};
	let t = e;
	return {
		x: t.x,
		y: t.y
	};
}
var $ = null;
function fe(e, t = {}) {
	if (typeof document > "u" || !document.body) return Promise.resolve();
	let n = typeof matchMedia < "u" && matchMedia("(prefers-reduced-motion: reduce)").matches, { x: r, y: i } = Q(e), a = t.shapes?.length ? t.shapes : [
		"heart",
		"star",
		"sparkle"
	], o = Math.min(n ? 6 : t.count ?? 14, 80), s = (t.spread ?? 90) * (n ? .4 : 1), c = t.size ?? 22, l = t.duration ?? 900, u = t.colors?.length ? t.colors : t.tone ? [
		`var(--moe-${t.tone})`,
		`var(--moe-${t.tone}-deep)`,
		"#fff"
	] : [
		"var(--moe-primary)",
		"var(--moe-lemon)",
		"var(--moe-sora)",
		"var(--moe-mint)",
		"var(--moe-lavender)",
		"#fff"
	];
	$ && $.isConnected || ($ = document.createElement("div"), $.className = "moe-burst", $.setAttribute("aria-hidden", "true"), document.body.appendChild($));
	let d = $, f = [];
	for (let e = 0; e < o; e++) {
		let t = a[e % a.length], p = u[e % u.length], m = document.createElement("span");
		m.className = "moe-burst__p";
		let h = c * (.6 + Math.random() * .7);
		m.style.cssText = `left:${r}px;top:${i}px;width:${h}px;height:${h}px;margin:${-h / 2}px 0 0 ${-h / 2}px`, m.innerHTML = `<svg viewBox="-14 -14 28 28" width="100%" height="100%"><path d="${de[t]}" fill="${p}" stroke="var(--moe-outline)" stroke-width="2" stroke-linejoin="round"/></svg>`, d.appendChild(m);
		let g = e / o * Math.PI * 2 + Math.random() * .6, _ = s * (.55 + Math.random() * .6), v = Math.cos(g) * _, y = Math.sin(g) * _ - s * .25, b = n ? 0 : (Math.random() - .5) * 120;
		if (typeof m.animate != "function") {
			m.remove();
			continue;
		}
		let x = m.animate([
			{
				transform: "translate(0,0) scale(0.2)",
				opacity: 1
			},
			{
				transform: `translate(${v * .8}px,${y * .8}px) scale(1.1) rotate(${b * .7}deg)`,
				opacity: 1,
				offset: .45
			},
			{
				transform: `translate(${v}px,${y + s * .35}px) scale(0.6) rotate(${b}deg)`,
				opacity: 0
			}
		], {
			duration: l * (.8 + Math.random() * .4),
			easing: "cubic-bezier(.2,.8,.3,1)",
			fill: "forwards"
		});
		f.push(x.finished.catch(() => void 0).then(() => m.remove()));
	}
	return Promise.all(f).then(() => {
		d.isConnected && !d.childElementCount && (d.remove(), $ === d && ($ = null));
	});
}
export { T as DISPLAY_FONT, ee as GLYPH_H, _ as GLYPH_W, B as MoeCounter, A as MoeElement, Y as MoeKaomoji, H as MoeLogo, U as MoeNeko, K as MoeSparkles, W as MoeStatus, g as advanceEm, fe as burst, m as counterDigits, h as counterThemes, e as cream, M as cssTone, Z as defineAll, X as elements, ne as esc, c as hash, t as heartPath, y as ink, J as kaomoji, oe as kaomojiMoods, q as kaomojiSets, p as logoDecos, x as logoSvg, k as n, te as nekoArt, v as nekoColors, d as nekoMoods, u as pixelDigits, w as renderCounter, D as renderLogo, C as renderNeko, E as renderStatus, i as resolveTone, l as rng, r as sparklePath, n as starPath, S as statusInfo, O as strokeDigit, re as strokeDigits, o as svgDoc, f as textWidthEm, ue as toast, a as toneNames, s as tones, b as uid };
