// Ortak davranışlar: mobilde sidebar aç/kapat
(function () {
  var btn = document.getElementById('menu-toggle');
  var aside = document.getElementById('app-sidebar');
  var backdrop = document.getElementById('sidebar-backdrop');
  if (!btn || !aside || !backdrop) return;

  function open() {
    aside.classList.remove('hidden');
    aside.classList.add('flex');
    backdrop.classList.remove('hidden');
    btn.setAttribute('aria-expanded', 'true');
  }
  function close() {
    aside.classList.add('hidden');
    aside.classList.remove('flex');
    backdrop.classList.add('hidden');
    btn.setAttribute('aria-expanded', 'false');
  }

  btn.addEventListener('click', function () {
    aside.classList.contains('hidden') ? open() : close();
  });
  backdrop.addEventListener('click', close);
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape') close(); });
  window.matchMedia('(min-width: 1024px)').addEventListener('change', function (e) {
    if (e.matches) { backdrop.classList.add('hidden'); btn.setAttribute('aria-expanded', 'false'); }
  });
})();

// Küçük bildirim: toast('Kaydedildi')
window.toast = function (msg) {
  var t = document.createElement('div');
  t.setAttribute('role', 'status');
  t.className = 'fixed left-1/2 -translate-x-1/2 bottom-24 lg:bottom-8 z-50 px-space-lg py-space-sm rounded-xl bg-on-surface text-surface font-label-md text-label-md shadow-lg';
  t.textContent = msg;
  document.body.appendChild(t);
  setTimeout(function () { t.remove(); }, 2500);
};

// CSP uyumlu davranışlar (satır içi onsubmit/onclick yerine data-* öznitelikleri):
//   <form data-confirm="Emin misiniz?">  → gönderimden önce onay sorar
//   <button data-print>                  → sayfayı yazdırır
document.addEventListener('submit', function (e) {
  var msg = e.target && e.target.getAttribute && e.target.getAttribute('data-confirm');
  if (msg && !window.confirm(msg)) e.preventDefault();
});
document.addEventListener('click', function (e) {
  var el = e.target && e.target.closest && e.target.closest('[data-print]');
  if (el) { e.preventDefault(); window.print(); }
});
// <select data-autosubmit>  → seçim değişince bulunduğu formu gönderir (JS yoksa formdaki buton kullanılır)
document.addEventListener('change', function (e) {
  var el = e.target;
  if (el && el.matches && el.matches('select[data-autosubmit]') && el.form) el.form.submit();
});
