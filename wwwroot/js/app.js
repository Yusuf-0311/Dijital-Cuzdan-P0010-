"use strict";

// SecureWallet web arayüzü. Çatı (framework) kullanılmadı: sade JavaScript + fetch.
// Sayfalar index.html'deki <section data-view="..."> bölümleridir; adres çubuğundaki #/home gibi
// "hash" değiştikçe ilgili bölüm gösterilir ve verisi API'den yüklenir.
//
// Güvenlik notları (sunumda sorulabilir):
// - Access token SADECE bellekte tutulur (sayfa kapanınca kaybolur, kalıcı depoda durmaz).
// - Refresh token sessionStorage'da: sekme kapanınca silinir ve sekmeler arasında paylaşılmaz.
//   Böylece iki sekme aynı refresh token'ı aynı anda kullanıp "tekrar kullanım" sayılmaz.
// - API'den gelen hiçbir metin innerHTML ile yazılmaz; hep textContent/createElement kullanılır (XSS).

const STORAGE = { refresh: "sw.refreshToken", user: "sw.fullName" };

const session = {
  accessToken: null,
  refreshToken: sessionStorage.getItem(STORAGE.refresh),
  fullName: sessionStorage.getItem(STORAGE.user)
};

const TYPE_LABELS = { Deposit: "Para yatırma", Withdraw: "Para çekme", Transfer: "Transfer", Payment: "Fatura ödemesi" };

// ---------------------------------------------------------------- Yardımcılar

const $ = selector => document.querySelector(selector);

function el(tag, props = {}, ...children) {
  const node = document.createElement(tag);
  for (const [key, value] of Object.entries(props)) {
    if (value === undefined || value === null || value === false) continue;
    if (key === "class") node.className = value;
    else if (key.startsWith("on")) node.addEventListener(key.slice(2), value);
    else node.setAttribute(key, value);
  }
  // Metinler text node olarak eklenir: içinde HTML olsa bile çalışmaz, düz yazı görünür.
  node.append(...children.filter(child => child !== null && child !== undefined));
  return node;
}

const formatMoney = (amount, currency = "TRY") =>
  new Intl.NumberFormat("tr-TR", { style: "currency", currency }).format(amount);

const formatDate = iso =>
  new Date(iso).toLocaleString("tr-TR", { dateStyle: "short", timeStyle: "short" });

let toastTimer;
function toast(message, kind = "") {
  const box = $("#toast");
  box.textContent = message;
  box.className = `toast ${kind}`;
  box.hidden = false;
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => { box.hidden = true; }, 5000);
}

const showError = error => toast(error.message || "Beklenmeyen bir hata oluştu.", "error");

// ---------------------------------------------------------------- API çağrıları

class ApiError extends Error {
  constructor(status, message, sessionEnded = false) {
    super(message);
    this.status = status;
    this.sessionEnded = sessionEnded; // oturum kapatıldıysa mesaj zaten gösterildi, tekrar gösterilmez
  }
}

// API hataları ProblemDetails biçiminde gelir: { title, detail, status, traceId, errors? }.
async function toApiError(response) {
  if (response.status === 429)
    return new ApiError(429, "Çok fazla istek gönderildi. Lütfen bir dakika sonra tekrar deneyin.");

  let problem = {};
  try { problem = await response.json(); } catch { /* gövdesiz hata */ }

  // Alan doğrulama hatası (400): { errors: { Password: ["Şifre en az..."] } }
  if (problem.errors) {
    const messages = Object.values(problem.errors).flat();
    if (messages.length > 0) return new ApiError(response.status, messages.join(" "));
  }
  if (response.status >= 500)
    return new ApiError(response.status, `Beklenmeyen bir hata oluştu. (Destek kodu: ${problem.traceId ?? "-"})`);

  return new ApiError(response.status, problem.detail || problem.title || `İstek başarısız (${response.status}).`);
}

// Bütün API çağrıları buradan geçer: token eklenir, 401 gelirse oturum bir kez yenilenip istek tekrarlanır.
async function api(path, { method = "GET", body, raw = false } = {}, canRetry = true) {
  const headers = {};
  if (body !== undefined) headers["Content-Type"] = "application/json";
  if (session.accessToken) headers.Authorization = `Bearer ${session.accessToken}`;

  const response = await fetch(path, {
    method,
    headers,
    body: body === undefined ? undefined : JSON.stringify(body)
  });

  // Giriş yapmışken 401: access token'ın süresi dolmuş. (Giriş formundaki 401 ise "şifre hatalı" demektir,
  // o durumda access token yoktur ve hata olduğu gibi gösterilir.)
  if (response.status === 401 && session.accessToken) {
    if (canRetry && session.refreshToken && await refreshSession()) return api(path, { method, body, raw }, false);
    endSession("Oturumunuzun süresi doldu, lütfen tekrar giriş yapın.");
    throw new ApiError(401, "Oturumunuzun süresi doldu.", true);
  }
  if (!response.ok) throw await toApiError(response);
  if (raw) return response;
  return response.status === 204 ? null : response.json();
}

// ---------------------------------------------------------------- Oturum

function saveSession(login) {
  session.accessToken = login.accessToken;
  session.refreshToken = login.refreshToken; // her yenilemede YENİ token gelir, eskisi geçersizdir
  session.fullName = login.fullName;
  sessionStorage.setItem(STORAGE.refresh, login.refreshToken);
  sessionStorage.setItem(STORAGE.user, login.fullName);
}

function clearSession() {
  session.accessToken = session.refreshToken = session.fullName = null;
  sessionStorage.removeItem(STORAGE.refresh);
  sessionStorage.removeItem(STORAGE.user);
}

// Aynı anda birden fazla istek 401 alırsa (ör. ana sayfadaki paralel çağrılar) yenileme TEK kez yapılır;
// diğerleri aynı sonucu bekler. Aksi halde aynı refresh token iki kez gider ve API bunu çalınma sayıp
// bütün oturumları kapatırdı.
let refreshInFlight = null;
function refreshSession() {
  refreshInFlight ??= (async () => {
    try {
      const response = await fetch("/api/auth/refresh", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ refreshToken: session.refreshToken })
      });
      if (!response.ok) return false;
      saveSession(await response.json());
      return true;
    } catch {
      return false;
    } finally {
      refreshInFlight = null;
    }
  })();
  return refreshInFlight;
}

function endSession(message) {
  clearSession();
  if (message) toast(message);
  location.hash = "#/login";
}

async function logout() {
  try {
    await api("/api/auth/logout", { method: "POST" }); // sunucuda bütün refresh token'lar iptal edilir
  } catch {
    // Sunucuya ulaşılamasa bile yerel oturum kapatılır.
  }
  endSession("Çıkış yapıldı.");
}

// ---------------------------------------------------------------- Formlar

const formValues = form => Object.fromEntries(new FormData(form).entries());
const parseAmount = value => Number(value); // input type=number, değer her zaman noktalı gelir

// Gönderim sırasında butonu kilitler (çift tıklamayla iki kez para gönderilmesin) ve hatayı gösterir.
function handleSubmit(form, handler) {
  form.addEventListener("submit", async event => {
    event.preventDefault();
    const button = form.querySelector("button[type=submit]");
    button.disabled = true;
    try {
      await handler(formValues(form), form);
    } catch (error) {
      if (!error.sessionEnded) showError(error);
    } finally {
      button.disabled = false;
    }
  });
}

// ---------------------------------------------------------------- Ortak parçalar

function transactionRow(tx, withReceipt = false) {
  const incoming = tx.direction === "In";
  const sign = incoming ? "+" : "−";
  const detail = [tx.counterparty, tx.description].filter(Boolean).join(" · ") || "-";
  return el("tr", {},
    el("td", {}, formatDate(tx.createdAt)),
    el("td", {}, TYPE_LABELS[tx.type] ?? tx.type),
    el("td", {}, detail),
    el("td", { class: `num ${incoming ? "in" : "out"}` }, `${sign}${formatMoney(tx.amount, tx.currency)}`),
    el("td", { class: "num" }, tx.balanceAfter == null ? "-" : formatMoney(tx.balanceAfter, tx.currency)),
    withReceipt
      ? el("td", {}, el("button", { type: "button", class: "link", onclick: () => downloadReceipt(tx.referenceNo).catch(showError) }, "PDF"))
      : null
  );
}

function fillRows(tbody, rows, columns, emptyText) {
  tbody.replaceChildren(...(rows.length > 0
    ? rows
    : [el("tr", {}, el("td", { colspan: columns, class: "empty" }, emptyText))]));
}

const limitText = limits =>
  `Bugün kalan çıkış limitiniz: ${formatMoney(limits.remainingToday, limits.currency)} ` +
  `(günlük ${formatMoney(limits.dailyLimit, limits.currency)}). Para çekme ve giden transferler bu limite sayılır.`;

// PDF, Authorization başlığı gerektirdiği için düz bir <a href> ile indirilemez:
// fetch ile blob olarak alınır ve geçici bir bağlantıyla kaydedilir.
async function downloadReceipt(referenceNo) {
  const response = await api(`/api/wallet/transactions/${encodeURIComponent(referenceNo)}/pdf`, { raw: true });
  const url = URL.createObjectURL(await response.blob());
  const link = el("a", { href: url, download: `dekont-${referenceNo}.pdf` });
  document.body.append(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

// ---------------------------------------------------------------- Sayfalar

async function loadHome() {
  const [summary, limits] = await Promise.all([api("/api/wallet/summary"), api("/api/wallet/limits")]);
  const wallet = summary.wallet;

  $("#home-balance").textContent = formatMoney(wallet.balance, wallet.currency);
  $("#home-wallet-no").textContent = wallet.walletNumber;
  $("#home-in").textContent = formatMoney(summary.monthIncoming, wallet.currency);
  $("#home-out").textContent = formatMoney(summary.monthOutgoing, wallet.currency);

  $("#home-limit-bar").max = limits.dailyLimit;
  $("#home-limit-bar").value = limits.usedToday;
  $("#home-limit-text").textContent =
    `Bugün ${formatMoney(limits.usedToday, limits.currency)} kullanıldı, ` +
    `${formatMoney(limits.remainingToday, limits.currency)} kaldı.`;

  fillRows($("#home-recent"), summary.recentTransactions.map(tx => transactionRow(tx)), 5, "Henüz işlem yok.");
}

async function loadMoney() {
  $("#money-limit").textContent = limitText(await api("/api/wallet/limits"));
}

// Transfer: para, kullanıcının "Doğrula" ile gördüğü (maskeli adı onayladığı) cüzdana gider.
// Bu yüzden gönderimde metin değil, doğrulamada dönen cüzdan Id'si kullanılır.
let verifiedRecipient = null;

async function loadTransfer() {
  const [limits, recents] = await Promise.all([
    api("/api/wallet/limits"),
    api("/api/transfers/recent-recipients?take=5")
  ]);
  $("#transfer-limit").textContent = limitText(limits);

  $("#recent-recipients").replaceChildren(...(recents.length > 0
    ? recents.map(r => el("li", {},
        el("span", { class: "grow" }, r.maskedName, el("br"), el("span", { class: "small muted" }, r.walletNumber)),
        el("span", { class: "small muted" }, `${r.transferCount} transfer`),
        el("button", { type: "button", class: "link", onclick: () => pickRecipient(r.walletNumber) }, "Seç")))
    : [el("li", { class: "muted" }, "Henüz kimseye para göndermediniz.")]));
}

function resetRecipient() {
  verifiedRecipient = null;
  $("#recipient-info").hidden = true;
  $("#transfer-submit").disabled = true;
}

async function verifyRecipient() {
  const query = $("#transfer-form").elements.recipient.value.trim();
  if (!query) return;
  resetRecipient();
  try {
    const recipient = await api(`/api/transfers/recipient?query=${encodeURIComponent(query)}`);
    verifiedRecipient = recipient;
    const info = $("#recipient-info");
    info.textContent = `Alıcı: ${recipient.maskedName} · ${recipient.walletNumber}`;
    info.hidden = false;
    $("#transfer-submit").disabled = false;
  } catch (error) {
    if (!error.sessionEnded) showError(error);
  }
}

// Son alıcı seçilince cüzdan numarası yazılır: alıcının telefonu/e-postası arayüze hiç gelmez.
function pickRecipient(walletNumber) {
  $("#transfer-form").elements.recipient.value = walletNumber;
  void verifyRecipient(); // hatalar verifyRecipient içinde yakalanıyor; sonucu bilerek beklenmiyor
}

async function submitTransfer(values, form) {
  if (!verifiedRecipient) return;
  const amount = parseAmount(values.amount);
  const ok = confirm(`${formatMoney(amount)} tutarını ${verifiedRecipient.maskedName} (${verifiedRecipient.walletNumber}) alıcısına göndermek istiyor musunuz?`);
  if (!ok) return;

  const tx = await api("/api/transfers", {
    method: "POST",
    body: { receiverWalletId: verifiedRecipient.walletId, amount, description: values.description || null }
  });
  toast(`Transfer tamamlandı. Yeni bakiye: ${formatMoney(tx.balanceAfter, tx.currency)} (Ref: ${tx.referenceNo})`, "success");
  form.reset();
  resetRecipient();
  await loadTransfer();
}

// ---------------------------------------------------------------- Faturalar
// Akış: tür → (elektrik/su/doğalgazda) şehir → kurum → abone no → sorgu → faturaları seç → öde.
// Tutar hiçbir yerde kullanıcıdan alınmaz: arayüz sadece "şu faturaları öde" der, tutarı sunucu hesaplar.

const billState = { categories: [], billers: [], inquiry: null };

const formatDay = isoDay => isoDay.split("-").reverse().join("."); // "2026-12-26" → "26.12.2026"

async function loadPayments() {
  if (billState.categories.length === 0) {
    billState.categories = await api("/api/payments/categories");
    $("#category-select").replaceChildren(...billState.categories.map(c => el("option", { value: c.code }, c.name)));
    await onCategoryChange();
  }
  await loadSavedPayments();
}

const selectedCategory = () => billState.categories.find(c => c.code === $("#category-select").value);

async function onCategoryChange() {
  const category = selectedCategory();
  clearInquiry();
  $("#city-field").hidden = !category?.requiresCity;
  if (category?.requiresCity) {
    const cities = await api(`/api/payments/cities?category=${encodeURIComponent(category.code)}`);
    $("#city-select").replaceChildren(...cities.map(city => el("option", { value: city }, city)));
  }
  await loadBillers();
}

async function loadBillers() {
  const category = selectedCategory();
  if (!category) return;
  const params = new URLSearchParams({ category: category.code });
  if (category.requiresCity) params.set("city", $("#city-select").value);

  billState.billers = await api(`/api/payments/billers?${params}`);
  $("#biller-select").replaceChildren(...billState.billers.map(b => el("option", { value: b.id }, `${b.name} (${b.shortName})`)));
  updateSubscriberLabel();
  clearInquiry();
}

function updateSubscriberLabel() {
  const biller = billState.billers.find(b => String(b.id) === $("#biller-select").value);
  $("#subscriber-label").textContent = biller?.subscriberNoLabel ?? "Abone No";
}

function clearInquiry() {
  billState.inquiry = null;
  $("#inquiry-result").hidden = true;
}

async function inquire(billerId, subscriberNo) {
  clearInquiry();
  // Abone no URL'ye değil gövdeye konur: istek günlüğüne kişisel veri düşmesin.
  billState.inquiry = await api("/api/payments/inquiry", { method: "POST", body: { billerId, subscriberNo } });
  renderInquiry();
}

function renderInquiry() {
  const inquiry = billState.inquiry;
  const hasBills = inquiry.bills.length > 0;

  $("#inquiry-holder").textContent = `${inquiry.billerName} · ${inquiry.subscriberNo} · Ad Soyad: ${inquiry.holderName}`;
  $("#inquiry-empty").hidden = hasBills;
  $("#pay-bills-form").hidden = !hasBills;
  $("#bill-list").replaceChildren(...inquiry.bills.map(billItem));
  updateBillsTotal();
  $("#inquiry-result").hidden = false;
}

function billItem(bill, index) {
  return el("li", { class: bill.isOverdue ? "overdue" : null },
    // İlk (en eski) fatura her zaman ödenir; kutusu kilitli.
    el("input", {
      type: "checkbox", value: bill.id, checked: true, disabled: index === 0,
      "data-index": index, "aria-label": bill.description, onchange: onBillToggle
    }),
    el("span", { class: "grow" },
      bill.description, el("br"),
      el("span", { class: "small" }, `Son ödeme: ${formatDay(bill.dueDate)}`),
      bill.isOverdue ? el("strong", { class: "small" }, " · Gecikmiş") : null),
    el("strong", { class: "num" }, formatMoney(bill.amount)));
}

const billCheckboxes = () => [...$("#bill-list").querySelectorAll("input[type=checkbox]")];
const selectedBillIds = () => billCheckboxes().filter(box => box.checked).map(box => Number(box.value));

// Seçim her zaman en eskiden başlayan kesintisiz bir aralıktır (API de böyle ister):
// bir fatura seçilirse ondan eskiler de seçilir, seçimi kaldırılırsa ondan yeniler de kaldırılır.
function onBillToggle(event) {
  const index = Number(event.target.dataset.index);
  billCheckboxes().forEach((box, i) => {
    if (event.target.checked && i < index) box.checked = true;
    if (!event.target.checked && i > index) box.checked = false;
  });
  updateBillsTotal();
}

function selectedTotal() {
  const ids = new Set(selectedBillIds());
  return billState.inquiry.bills.filter(b => ids.has(b.id)).reduce((sum, b) => sum + b.amount, 0);
}

function updateBillsTotal() {
  $("#bills-total").textContent = formatMoney(selectedTotal());
}

async function submitBills(values, form) {
  const inquiry = billState.inquiry;
  if (!inquiry) return;

  const billIds = selectedBillIds();
  const saveForLater = values.saveForLater === "on";
  if (saveForLater && !values.nickname?.trim()) {
    toast("Kaydetmek için bir kayıt adı girin.", "error");
    return;
  }
  if (!confirm(`${inquiry.billerName}: ${billIds.length} fatura, toplam ${formatMoney(selectedTotal())} ödensin mi?`)) return;

  try {
    const tx = await api("/api/payments/pay-bills", {
      method: "POST",
      body: {
        billerId: inquiry.billerId,
        subscriberNo: inquiry.subscriberNo,
        billIds,
        saveForLater,
        nickname: saveForLater ? values.nickname.trim() : null
      }
    });
    toast(`Ödeme tamamlandı. Yeni bakiye: ${formatMoney(tx.balanceAfter, tx.currency)} (Ref: ${tx.referenceNo})`, "success");
    form.reset();
    $("#nickname-field").hidden = true;
    await loadSavedPayments();
    await inquire(inquiry.billerId, inquiry.subscriberNo); // kalan borçları göster
  } catch (error) {
    // 409: faturalardan biri bu arada (başka bir sekmede/istekte) ödenmiş. Liste yenilenir.
    if (error.status !== 409) throw error;
    toast("Faturalardan biri bu arada ödenmiş. Faturaları yeniden sorgulayın; liste yenilendi.", "error");
    await inquire(inquiry.billerId, inquiry.subscriberNo);
  }
}

// Formu kayıtlı ödemenin türü → şehri → kurumuna getirir. Şehir kayıtta tutulmadığı için
// kurumun şehri, o türdeki bütün kurumların listesinden bulunur.
async function fillInquiryForm(item) {
  $("#category-select").value = item.category;
  await onCategoryChange();

  if (selectedCategory()?.requiresCity) {
    const all = await api(`/api/payments/billers?category=${encodeURIComponent(item.category)}`);
    const city = all.find(b => b.id === item.billerId)?.city;
    if (city) {
      $("#city-select").value = city;
      await loadBillers();
    }
  }

  $("#biller-select").value = String(item.billerId);
  updateSubscriberLabel();
  $("#subscriber-input").value = item.subscriberNo;
}

async function loadSavedPayments() {
  const saved = await api("/api/payments/saved");
  $("#saved-payments").replaceChildren(...(saved.length > 0
    ? saved.map(savedPaymentItem)
    : [el("li", { class: "muted" }, "Kayıtlı ödemeniz yok. Ödeme yaparken \"Bu aboneliği kaydet\"i işaretleyin.")]));
}

function savedPaymentItem(item) {
  // Kayıtlı ödemeye tıklanınca form o kuruma göre doldurulur ve doğrudan sorgu yapılır;
  // tutar her seferinde güncel faturalardan gelir.
  const query = async () => {
    await fillInquiryForm(item);
    await inquire(item.billerId, item.subscriberNo);
  };

  const remove = async () => {
    if (!confirm(`"${item.nickname}" kaydını silmek istiyor musunuz?`)) return;
    await api(`/api/payments/saved/${item.id}`, { method: "DELETE" });
    await loadSavedPayments();
  };

  return el("li", {},
    el("span", { class: "grow" },
      el("strong", {}, item.nickname), el("br"),
      el("span", { class: "small muted" }, `${item.billerName} · ${item.subscriberNo}`)),
    el("button", { type: "button", onclick: () => query().catch(showError) }, "Sorgula"),
    el("button", { type: "button", class: "danger", onclick: () => remove().catch(showError) }, "Sil"));
}

const historyState = { page: 1, pageSize: 10, filter: {} };

// Tarih seçici yerel (Türkiye) günü verir; API UTC bekler. Günün başı ve sonu UTC'ye çevrilir,
// böylece "bitiş" olarak seçilen günün işlemleri de listeye girer.
const dayStartUtc = day => new Date(`${day}T00:00:00`).toISOString();
const dayEndUtc = day => new Date(`${day}T23:59:59.999`).toISOString();

async function loadHistory() {
  const params = new URLSearchParams({ page: historyState.page, pageSize: historyState.pageSize });
  if (historyState.filter.type) params.set("type", historyState.filter.type);
  if (historyState.filter.from) params.set("from", dayStartUtc(historyState.filter.from));
  if (historyState.filter.to) params.set("to", dayEndUtc(historyState.filter.to));

  const result = await api(`/api/wallet/transactions?${params}`);
  const pageCount = Math.max(1, Math.ceil(result.totalCount / result.pageSize));

  fillRows($("#history-rows"), result.items.map(tx => transactionRow(tx, true)), 6, "Bu kriterlere uyan işlem yok.");
  $("#history-page").textContent = `Sayfa ${result.page} / ${pageCount} (${result.totalCount} işlem)`;
  $("#history-prev").disabled = result.page <= 1;
  $("#history-next").disabled = result.page >= pageCount;
}

async function submitPasswordChange(values) {
  if (values.newPassword !== values.newPasswordAgain) {
    toast("Yeni şifreler birbiriyle aynı değil.", "error");
    return;
  }
  await api("/api/auth/change-password", {
    method: "POST",
    body: { currentPassword: values.currentPassword, newPassword: values.newPassword }
  });
  // API şifre değişince bütün refresh token'ları iptal eder; arayüz de yeniden giriş ister.
  endSession("Şifreniz değiştirildi. Lütfen yeni şifrenizle giriş yapın.");
}

// ---------------------------------------------------------------- Yönlendirme (router)

const VIEWS = {
  login: null,
  home: loadHome,
  money: loadMoney,
  transfer: loadTransfer,
  payments: loadPayments,
  history: loadHistory,
  profile: null
};

async function route() {
  const requested = location.hash.replace("#/", "");
  const view = Object.hasOwn(VIEWS, requested) ? requested : "home";
  const loggedIn = Boolean(session.accessToken);

  if (view !== "login" && !loggedIn) { location.hash = "#/login"; return; }
  if (view === "login" && loggedIn) { location.hash = "#/home"; return; }

  document.querySelectorAll("[data-view]").forEach(section => { section.hidden = section.dataset.view !== view; });
  $("#topbar").hidden = !loggedIn;
  $("#current-user").textContent = session.fullName ?? "";
  document.querySelectorAll("#nav a").forEach(link => link.classList.toggle("active", link.hash === `#/${view}`));

  try {
    await VIEWS[view]?.();
  } catch (error) {
    if (!error.sessionEnded) showError(error);
  }
}

// Demo için algoritmaya uyan rastgele bir TC kimlik no üretir (gerçek bir kişiye ait değildir).
// Sunucudaki kontrolün (PersonalDataRules.NationalId) aynısı: ilk hane 0 olamaz;
// 10. hane = ((1,3,5,7,9. hanelerin toplamı) × 7 − (2,4,6,8. hanelerin toplamı)) mod 10;
// 11. hane = ilk 10 hanenin toplamı mod 10.
function generateDemoNationalId() {
  const random = max => crypto.getRandomValues(new Uint32Array(1))[0] % max;
  const d = [1 + random(9)];
  for (let i = 1; i < 9; i++) d.push(random(10));
  const oddSum = d[0] + d[2] + d[4] + d[6] + d[8];
  const evenSum = d[1] + d[3] + d[5] + d[7];
  d.push(((oddSum * 7 - evenSum) % 10 + 10) % 10);
  d.push(d.reduce((sum, digit) => sum + digit, 0) % 10);
  return d.join("");
}

// ---------------------------------------------------------------- Olay bağlantıları

function bindEvents() {
  document.querySelectorAll(".tab").forEach(tab => tab.addEventListener("click", () => {
    document.querySelectorAll(".tab").forEach(t => t.classList.toggle("active", t === tab));
    $("#login-form").hidden = tab.dataset.tab !== "login-form";
    $("#register-form").hidden = tab.dataset.tab !== "register-form";
  }));

  handleSubmit($("#login-form"), async values => {
    const login = await api("/api/auth/login", { method: "POST", body: { identifier: values.identifier.trim(), password: values.password } });
    saveSession(login);
    location.hash = "#/home";
  });

  handleSubmit($("#register-form"), async values => {
    // Doğum tarihi "yyyy-mm-dd" olarak gider (API'de DateOnly). TC algoritması, 18 yaş ve telefon
    // biçimi sunucuda da kontrol edilir; tarayıcıdaki kontroller sadece kullanıcıya erken uyarı içindir.
    await api("/api/auth/register", { method: "POST", body: values });
    const login = await api("/api/auth/login", { method: "POST", body: { identifier: values.email, password: values.password } });
    saveSession(login);
    toast("Hesabınız oluşturuldu, hoş geldiniz!", "success");
    location.hash = "#/home";
  });

  $("#logout-btn").addEventListener("click", logout);
  $("#demo-national-id").addEventListener("click", () => {
    $("#register-form").elements.nationalId.value = generateDemoNationalId();
  });

  $("#copy-wallet-no").addEventListener("click", async () => {
    try {
      await navigator.clipboard.writeText($("#home-wallet-no").textContent);
      toast("Cüzdan numarası kopyalandı.", "success");
    } catch {
      toast("Kopyalanamadı; numarayı elle seçip kopyalayın.", "error");
    }
  });

  for (const [formId, path, verb] of [["#deposit-form", "deposit", "yatırıldı"], ["#withdraw-form", "withdraw", "çekildi"]]) {
    handleSubmit($(formId), async (values, form) => {
      const tx = await api(`/api/wallet/${path}`, {
        method: "POST",
        body: { amount: parseAmount(values.amount), description: values.description || null }
      });
      toast(`${formatMoney(tx.amount, tx.currency)} ${verb}. Yeni bakiye: ${formatMoney(tx.balanceAfter, tx.currency)}`, "success");
      form.reset();
      await loadMoney();
    });
  }

  $("#verify-recipient").addEventListener("click", verifyRecipient);
  $("#transfer-form").elements.recipient.addEventListener("input", resetRecipient); // alıcı değişirse yeniden doğrulanmalı
  handleSubmit($("#transfer-form"), submitTransfer);

  $("#category-select").addEventListener("change", () => { onCategoryChange().catch(showError); });
  $("#city-select").addEventListener("change", () => { loadBillers().catch(showError); });
  $("#biller-select").addEventListener("change", () => { updateSubscriberLabel(); clearInquiry(); });
  $("#subscriber-input").addEventListener("input", clearInquiry); // numara değişince eski sonuç ödenemesin
  $("#save-for-later").addEventListener("change", event => { $("#nickname-field").hidden = !event.target.checked; });
  handleSubmit($("#inquiry-form"), values => inquire(Number(values.billerId), values.subscriberNo.trim()));
  handleSubmit($("#pay-bills-form"), submitBills);

  handleSubmit($("#history-filter"), async values => {
    historyState.filter = values;
    historyState.page = 1;
    await loadHistory();
  });
  $("#history-prev").addEventListener("click", () => { historyState.page -= 1; loadHistory().catch(showError); });
  $("#history-next").addEventListener("click", () => { historyState.page += 1; loadHistory().catch(showError); });

  handleSubmit($("#password-form"), async (values, form) => {
    await submitPasswordChange(values);
    form.reset();
  });

  window.addEventListener("hashchange", route);
}

// Sayfa yenilendiğinde access token bellekten silinmiştir; sekmede refresh token varsa
// yeni bir access token alınır ve kullanıcı tekrar şifre girmeden devam eder.
async function start() {
  bindEvents();
  if (session.refreshToken && !(await refreshSession())) clearSession();
  await route();
}

// Açılışta bir hata olursa (ör. oturum yenilenirken ağ hatası) kullanıcı boş ekranda kalmasın, mesaj görsün.
start().catch(showError);
