// Draws the page from window.APP. Shared by every app's page.
(function () {
  "use strict";
  var A = window.APP, root = document.documentElement, app = document.getElementById("app");
  var repo = "https://github.com/" + A.repo;
  var download = repo + "/releases/latest/download/" + A.setup;
  var colors = ["#FF7A00", "#2F7DF6", "#F5B800", "#20B254", "#8B5CF6", "#EE3344"];
  var lang = stored("lang") || ((navigator.language || "").indexOf("ar") === 0 ? "ar" : "en");
  var theme = stored("theme") || "dark";
  var accent = stored("accent-" + A.name) || A.accent;
  var version = A.version, picked = 0;

  function stored(k) { try { return localStorage.getItem(k); } catch (e) { return null; } }
  function keep(k, v) { try { localStorage.setItem(k, v); } catch (e) { } }
  function t(pair) { return esc(pair[lang === "ar" ? 0 : 1]); }
  function esc(s) { return String(s).replace(/[&<>"]/g, function (c) { return { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" }[c]; }); }
  function pic(path) { return path.replace("{lang}", lang); }

  function paint() {
    var n = parseInt(accent.slice(1), 16), r = n >> 16, g = n >> 8 & 255, b = n & 255;
    root.style.setProperty("--accent", accent);
    root.style.setProperty("--on-accent", r * 0.299 + g * 0.587 + b * 0.114 > 165 ? "#201600" : "#fff");
  }

  function swatches() {
    var own = colors.indexOf(accent.toUpperCase()) < 0;
    return '<div class="swatches" role="group" aria-label="' + t(["لون الصفحة", "Page color"]) + '">' +
      colors.map(function (c, i) {
        return '<button class="swatch" data-color="' + c + '" style="--c:' + c + '" aria-pressed="' + (c === accent.toUpperCase()) + '" aria-label="' + (i + 1) + '"></button>';
      }).join("") +
      '<label class="swatch any' + (own ? " on" : "") + '" title="' + t(["لون من اختيارك", "A color of your own"]) + '"><input type="color" id="own" value="' + accent + '"></label></div>';
  }

  function section(id, title, body) { return '<section id="' + id + '"><h2>' + title + "</h2>" + body + "</section>"; }

  function draw() {
    var ar = lang === "ar";
    root.lang = lang; root.dir = ar ? "rtl" : "ltr"; root.dataset.theme = theme;
    document.title = A.name + " · " + A.tagline[ar ? 0 : 1];
    paint();
    var stars = "";
    for (var i = 0; i < 60; i++) stars += '<i style="left:' + (i * 61.8 % 100).toFixed(1) + "%;top:" + (i * 37.3 % 70).toFixed(1) + "%;opacity:" + (0.25 + (i % 5) / 10) + '"></i>';

    app.innerHTML =
      '<div class="sky" aria-hidden="true">' + stars +
        '<svg viewBox="0 0 1440 220" preserveAspectRatio="none"><path class="h1" d="M0 90C180 40 330 60 520 100s330 30 520-20 300-30 400 10V220H0z"/><path class="h2" d="M0 140c200-40 380 20 600 20s320-60 540-50 220 40 300 30v80H0z"/><path class="h3" d="M0 185c240-30 420 25 720 10s420-35 720-15v40H0z"/></svg></div>' +
      '<header><a class="brand" href="#top"><img src="page/icon.png" alt=""><span>' + esc(A.name) + "</span></a>" +
        '<nav><a href="#tour">' + t(["الجولة", "Tour"]) + '</a><a href="#faq">' + t(A.faq.title) + '</a><a href="' + repo + '">GitHub</a></nav>' +
        '<button class="small" id="theme" aria-label="' + t(["غامق أو فاتح", "Dark or light"]) + '">' + (theme === "dark" ? "☀" : "☾") + "</button>" +
        '<button class="small" id="lang">' + (ar ? "English" : "العربية") + "</button></header>" +
      '<main id="top">' +
        '<div class="hero"><p class="eyebrow">' + t(A.tagline) + "</p>" +
          '<h1><img src="page/icon.png" alt=""><span>' + esc(A.name) + "</span></h1>" +
          '<p class="intro">' + t(A.intro) + "</p>" +
          '<p class="actions"><a class="btn main" href="' + download + '">' + t(["نزّل لويندوز", "Download for Windows"]) + '</a><a class="btn" href="' + repo + '">' + t(["الكود على GitHub", "Source on GitHub"]) + "</a></p>" +
          '<p class="meta">' + t(["النسخة", "Version"]) + ' <b id="version">' + esc(version) + "</b><br>" + t(A.needs) + "</p>" +
          swatches() +
          '<a class="full" href="' + pic(A.shot) + '"><img class="window" src="' + pic(A.shot) + '" alt="' + esc(A.name) + '" width="1530" height="1050"></a></div>' +
        '<section id="facts"><h2>' + t(A.factsTitle) + '</h2><ul class="facts">' + A.facts.map(function (f) {
          return '<li><p class="count"><b>' + esc(f[0]) + "</b> <span>" + t(f[1]) + "</span></p><p>" + t(f[2]) + "</p>" +
            (f[3].length ? '<ul class="chips">' + f[3].map(function (c) { return "<li" + (c[1] ? ' style="--c:' + c[1] + '"' : "") + ' dir="auto">' + t(c[0]) + "</li>"; }).join("") + "</ul>" : "") + "</li>";
        }).join("") + "</ul></section>" +
        section("flow", t(A.flow.title), '<ol class="flow">' + A.flow.steps.map(function (s) { return "<li><h3>" + t(s[0]) + "</h3><p>" + t(s[1]) + "</p></li>"; }).join("") + "</ol>") +
        section("tour", t(A.tour.title), '<div class="tour"><div class="tabs" role="tablist">' +
          A.tour.items.map(function (it, i) { return '<button role="tab" data-tab="' + i + '" aria-selected="' + (i === picked) + '">' + t(it[0]) + "</button>"; }).join("") +
          '</div><figure><figcaption id="said">' + t(A.tour.items[picked][1]) + '</figcaption><a class="full" id="whole" href="' + pic(A.tour.items[picked][2]) + '"><img id="shown" loading="lazy" src="' + pic(A.tour.items[picked][2]) + '" alt="' + t(A.tour.items[picked][0]) + '" width="1530" height="1050"></a></figure></div>') +
        section("also", t(A.cards.title), '<ul class="cards">' + A.cards.items.map(function (c) { return "<li><h3>" + t(c[0]) + "</h3><p>" + t(c[1]) + "</p></li>"; }).join("") + "</ul>") +
        section("honest", t(A.honest.title), '<ul class="honest">' + A.honest.items.map(function (h) { return "<li>" + t(h) + "</li>"; }).join("") + "</ul>") +
        section("faq", t(A.faq.title), A.faq.items.map(function (q) { return "<details><summary>" + t(q[0]) + "</summary><p>" + t(q[1]) + "</p></details>"; }).join("")) +
        '<div class="last"><a class="btn main" href="' + download + '">' + t(["نزّل", "Download"]) + " " + esc(A.name) + "</a></div>" +
      "</main>" +
      '<footer><span class="flix"><img src="page/flix.png" alt=""> FLIX</span><a href="' + repo + '/issues">' + t(["مشكلة أو فكرة؟", "A problem or an idea?"]) + '</a><a href="' + repo + '/blob/main/LICENSE">GPL-3.0</a></footer>';
  }

  app.addEventListener("click", function (e) {
    var b = e.target.closest("button");
    if (!b) return;
    if (b.id === "lang") { lang = lang === "ar" ? "en" : "ar"; keep("lang", lang); draw(); }
    else if (b.id === "theme") { theme = theme === "dark" ? "light" : "dark"; keep("theme", theme); draw(); }
    else if (b.dataset.color) { choose(b.dataset.color); }
    else if (b.dataset.tab) {
      picked = +b.dataset.tab;
      var it = A.tour.items[picked], img = document.getElementById("shown");
      app.querySelectorAll("[data-tab]").forEach(function (x) { x.setAttribute("aria-selected", x === b); });
      document.getElementById("said").textContent = it[1][lang === "ar" ? 0 : 1];
      img.src = pic(it[2]); document.getElementById("whole").href = img.src; img.alt = it[0][lang === "ar" ? 0 : 1];
    }
  });
  app.addEventListener("input", function (e) { if (e.target.id === "own") { accent = e.target.value; keep("accent-" + A.name, accent); paint(); } });
  app.addEventListener("change", function (e) { if (e.target.id === "own") choose(e.target.value); });

  // Recolors in place, so the page keeps its spot.
  function choose(c) {
    accent = c; keep("accent-" + A.name, c); paint();
    app.querySelector(".swatches").outerHTML = swatches();
  }

  draw();

  fetch("https://api.github.com/repos/" + A.repo + "/releases/latest")
    .then(function (r) { return r.ok ? r.json() : null; })
    .then(function (j) {
      if (!j || !j.tag_name) return;
      version = j.tag_name.replace(/^v/, "");
      document.getElementById("version").textContent = version;
    })
    .catch(function () { });
})();
