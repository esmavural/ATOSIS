// LOGIN SAYFASI JAVASCRIPT

// LOGIN SAYFASI JAVASCRIPT

function togglePassword() {
    const passwordInput = document.getElementById('Password');
    const buttonIcon = document.getElementById('togglePasswordIcon');

    if (passwordInput.type === 'password') {
        passwordInput.type = 'text';
        buttonIcon.classList.remove('fa-eye-slash');
        buttonIcon.classList.add('fa-eye');
    } else {
        passwordInput.type = 'password';
        buttonIcon.classList.remove('fa-eye');
        buttonIcon.classList.add('fa-eye-slash');
    }
}

function refreshCaptcha() {
    const img = document.getElementById('captchaImage');
    if (img) {
        img.src = '/Login?handler=Captcha&t=' + Date.now();
    }
    const input = document.getElementById('CaptchaInput');
    if (input) {
        input.value = '';
        input.focus();
    }
}

document.addEventListener('DOMContentLoaded', function () {
    const loginForm = document.getElementById('loginForm');
    const overlay = document.getElementById('loginLoadingOverlay');
    const submitBtn = document.getElementById('loginSubmitBtn');

    if (loginForm && overlay) {
        loginForm.addEventListener('submit', function () {
            overlay.classList.add('show');
            if (submitBtn) {
                submitBtn.disabled = true;
            }
        });
    }
});

window.addEventListener('pageshow', function (event) {
    if (event.persisted) {
        const overlay = document.getElementById('loginLoadingOverlay');
        const submitBtn = document.getElementById('loginSubmitBtn');
        if (overlay) overlay.classList.remove('show');
        if (submitBtn) submitBtn.disabled = false;
    }
});


// GENEL NAVİGASYON VE SIDEBAR

function showView(viewName, pushHistory = true) {
    document.querySelectorAll('.view-section').forEach(el => el.classList.remove('active'));
    document.querySelectorAll('.sidebar-menu a').forEach(el => el.classList.remove('active'));

    const targetView = document.getElementById('view-' + viewName);
    if (targetView) {
        targetView.classList.add('active');
        // SAYFA YENİLENDİĞİNDE HATIRLAMASI İÇİN KAYDET
        try { localStorage.setItem('atosis_last_view', viewName); } catch (e) { }
    }

    const targetLink = document.getElementById('link-' + viewName);
    if (targetLink) targetLink.classList.add('active');

    // TARAYICI GEÇMİŞİ YÖNETİMİ (Geri tuşu için)
    if (pushHistory && window.history && window.history.pushState) {
        if (!history.state || history.state.view !== viewName) {
            window.history.pushState({ view: viewName }, '', window.location.pathname);
        }
    }

    if (window.innerWidth <= 768) {
        const sidebar = document.getElementById('sidebar');
        if (sidebar && !sidebar.classList.contains('closed')) toggleSidebar();
    }

    if (viewName === 'user-applications') {
        resetTableFilter('userAppsTable');
        currentPage['userAppsTable'] = 1; 
        setupPagination('userAppsTable', 'pagination-user');
    } else if (viewName === 'incoming-apps') {
        resetTableFilter('incomingAppsTable');
        currentPage['incomingAppsTable'] = 1; 
        setupPagination('incomingAppsTable', 'pagination-incoming'); 
    } else if (viewName === 'commission-decisions') {
        resetTableFilter('commissionDecisionsTable');
        currentPage['commissionDecisionsTable'] = 1; 
        setupPagination('commissionDecisionsTable', 'pagination-decisions'); 
    } else if (viewName === 'all-users') {
        resetTableFilter('sekreteryaUsersTable');
    } else if (viewName === 'profile') {
        const curEl = document.getElementById('ownPwdCurrent');
        if (curEl) curEl.value = '';
        if (typeof resetOwnPasswordModal === 'function') resetOwnPasswordModal();
    }
}

// Dashboard kutucuklarından filtreleme yaparak geçiş sağlar (generic)
function showAndFilterMulti(viewName, statusIds, tableId) {
    showView(viewName, true);
    setTimeout(() => {
        const table = document.getElementById(tableId);
        if (!table) return;
        const rows = table.querySelectorAll('tbody tr');
        const list = statusIds && statusIds.length ? statusIds.map(x => String(x)) : null;

        rows.forEach(row => {
            const rowStatus = row.getAttribute('data-status');
            if (!list || list.includes(rowStatus)) {
                row.removeAttribute('data-filtered-out');
            } else {
                row.setAttribute('data-filtered-out', 'true');
            }
        });

        currentPage[tableId] = 1;
        setupPagination(tableId, tableId === 'incomingAppsTable' ? 'pagination-incoming' : 'pagination-decisions');
    }, 50);
}

function showAndFilter(viewName, statusId, tableId) {
    // Dashboard kartına tıklama bir "navigasyon" olduğu için geçmişe yaz (true)
    showView(viewName, true);

    setTimeout(() => {
        const table = document.getElementById(tableId);
        if (!table) {
            console.error("Tablo bulunamadı: " + tableId);
            return;
        }

        const rows = table.querySelectorAll('tbody tr');
        let foundMatch = false;

        rows.forEach(row => {
            const rowStatus = row.getAttribute('data-status');

            // KRİTİK DÜZELTME: style.display yerine data-filtered-out kullanıyoruz
            if (statusId === null || statusId === undefined || statusId === "" || rowStatus == statusId) {
                row.removeAttribute('data-filtered-out');
                foundMatch = true;
            } else {
                row.setAttribute('data-filtered-out', 'true'); 
            }
        });

        if (!foundMatch && statusId !== null) {
            console.warn("Filtreleme kriterine uygun veri bulunamadı.");
        }

        // FİLTRELEME BİTTİKTEN SONRA SAYFALAMAYI TETİKLE (setTimeout içinde olmalı)
        currentPage[tableId] = 1; 
        const paginationId = (tableId === 'incomingAppsTable') ? 'pagination-incoming' :
            (tableId === 'commissionDecisionsTable') ? 'pagination-decisions' :
                'pagination-user'; 
        setupPagination(tableId, paginationId);

    }, 50);
}

// Tablo filtrelerini sıfırlamak için yardımcı
function resetTableFilter(tableId) {
    const table = document.getElementById(tableId);
    if (!table) return;
    const rows = table.querySelectorAll('tbody tr');
    rows.forEach(row => {
        row.removeAttribute('data-filtered-out'); // Filtre işaretini kaldır
    });
}


function wireIncomingAppsFilters() {
    const nameEl = document.getElementById('incomingAppsFilterName');
    const donemEl = document.getElementById('incomingAppsFilterDonem');
    const resetBtn = document.getElementById('incomingAppsFilterReset');
    const table = document.getElementById('incomingAppsTable');
    if (!table) return;

    const apply = () => {
        const q = (nameEl && nameEl.value ? nameEl.value : '').trim().toLowerCase();
        const d = donemEl && donemEl.value ? String(donemEl.value) : '';

        table.querySelectorAll('tbody tr').forEach(tr => {
            const app = tr.getAttribute('data-applicant-search') || '';
            const donId = tr.getAttribute('data-donem-id') || '';
            const okName = !q || app.includes(q);
            const okDon = !d || donId === d;

            if (okName && okDon) {
                tr.removeAttribute('data-filtered-out');
            } else {
                tr.setAttribute('data-filtered-out', 'true');
            }
        });
        currentPage['incomingAppsTable'] = 1;
        setupPagination('incomingAppsTable', 'pagination-incoming');
    };

    if (nameEl) nameEl.addEventListener('input', apply);
    if (donemEl) donemEl.addEventListener('change', apply);
    if (resetBtn) {
        resetBtn.addEventListener('click', () => {
            if (nameEl) nameEl.value = '';
            if (donemEl) donemEl.value = '';
            apply();
        });
    }
}

function wireCommissionDecisionsFilters() {
    const nameEl = document.getElementById('commissionDecisionsFilterName');
    const donemEl = document.getElementById('commissionDecisionsFilterDonem');
    const resetBtn = document.getElementById('commissionDecisionsFilterReset');
    const table = document.getElementById('commissionDecisionsTable');

    if (!table) return;

    const apply = () => {
        // Arama metnini al ve Türkçe karakterlere uygun küçük harfe çevir
        const q = (nameEl ? nameEl.value : '').trim().toLocaleLowerCase('tr-TR');
        const d = donemEl && donemEl.value ? String(donemEl.value) : '';

        table.querySelectorAll('tbody tr').forEach(tr => {
            const app = (tr.getAttribute('data-applicant-search') || '').toLocaleLowerCase('tr-TR');
            const donId = tr.getAttribute('data-donem-id') || '';

            const okName = !q || app.includes(q);
            const okDon = !d || donId === d;

            if (okName && okDon) {
                tr.removeAttribute('data-filtered-out');
            } else {
                tr.setAttribute('data-filtered-out', 'true');
            }
        });

        if (typeof currentPage !== 'undefined' && currentPage['commissionDecisionsTable']) {
            currentPage['commissionDecisionsTable'] = 1;
        }
        setupPagination('commissionDecisionsTable', 'pagination-decisions');
    };

    if (nameEl) nameEl.addEventListener('input', apply);
    if (donemEl) donemEl.addEventListener('change', apply);
    if (resetBtn) {
        resetBtn.addEventListener('click', () => {
            if (nameEl) nameEl.value = '';
            if (donemEl) donemEl.value = '';
            apply();
        });
    }
}

function wireSekreteryaUsersFilters() {
    const nameEl = document.getElementById('sekreteryaUsersFilterName');
    const tipEl = document.getElementById('sekreteryaUsersFilterTip');
    const resetBtn = document.getElementById('sekreteryaUsersFilterReset');
    const table = document.getElementById('sekreteryaUsersTable');
    if (!table) return;

    const apply = () => {
        const q = (nameEl ? nameEl.value : '').trim().toLowerCase();
        const tip = tipEl ? tipEl.value : '';

        table.querySelectorAll('tbody tr').forEach(tr => {
            const name = (tr.cells[0] ? tr.cells[0].textContent : '').toLowerCase();
            const basvuran = tr.getAttribute('data-basvuran');
            const okName = !q || name.includes(q);
            let okTip = true;
            if (tip === 'basvuran') {
                okTip = basvuran === '1';
            } else if (tip === 'normal') {
                okTip = basvuran === '0';
            }

            if (okName && okTip) {
                tr.removeAttribute('data-filtered-out');
                tr.style.display = '';
            } else {
                tr.setAttribute('data-filtered-out', 'true');
                tr.style.display = 'none';
            }
        });
    };

    if (nameEl) nameEl.addEventListener('input', apply);
    if (tipEl) tipEl.addEventListener('change', apply);
    if (resetBtn) resetBtn.addEventListener('click', () => {
        if (nameEl) nameEl.value = '';
        if (tipEl) tipEl.value = '';
        apply();
    });
}

function toggleSidebar() {
    const sidebar = document.getElementById('sidebar');
    const body = document.body;
    if (sidebar) {
        sidebar.classList.toggle('closed');
        body.classList.toggle('sidebar-closed');
    }
}

function openFinalizeModal(id, no) {
    if (window.isAtddik || window.isSecretariatReadOnly) {
        Swal.fire('Yetkisiz İşlem', 'Bu işlemi yalnızca Birim Komisyonu üyeleri gerçekleştirebilir.', 'warning');
        return;
    }
    if (!window.isBirimEvrakTeslimAcik && !hasIstisna) {
        Swal.fire({
            icon: 'warning',
            title: 'Süreç Tamamlanamaz',
            text: 'Evrak teslim süresi dolmuştur veya henüz başlamamıştır. Belirlenen takvim dışında başvuru sonlandırılamaz.',
            confirmButtonColor: '#1e3c72',
            confirmButtonText: 'Tamam'
        });
        return;
    }

    const form = document.getElementById('finalizeForm');
    if (form) form.reset();

    const idInput = document.getElementById('finBasvuruId');
    const noSpan = document.getElementById('finBasvuruNo');

    if (idInput) idInput.value = id;
    if (noSpan) noSpan.textContent = no;

    const modalEl = document.getElementById('finalizeModal');
    if (modalEl) {
        bootstrap.Modal.getOrCreateInstance(modalEl).show();
    }
}

function confirmDispatchToAtddik(id, no, hasIstisna = false) {
    if (!window.isKomisyonBaskani) {
        Swal.fire('Yetkisiz İşlem', 'ATDDİK\'e sevk etme yetkisi yalnızca Birim Komisyonu Başkanına aittir.', 'warning');
        return;
    }
    if (!window.isBirimEvrakTeslimAcik && !hasIstisna) {
        Swal.fire('Süreç Tamamlanamaz', 'Evrak teslim süresi dolmuştur veya henüz başlamamıştır.', 'warning');
        return;
    }

    Swal.fire({
        title: 'ATDDİK\'e Sevk Et',
        text: `${no} numaralı başvuruyu onaylayıp ATDDİK'e sevk etmek istediğinize emin misiniz?`,
        icon: 'question',
        showCancelButton: true,
        confirmButtonColor: '#1e3c72',
        cancelButtonColor: '#6c757d',
        confirmButtonText: 'Evet',
        cancelButtonText: 'Vazgeç',
        reverseButtons: true
    }).then((result) => {
        if (result.isConfirmed) {
            const idInput = document.getElementById('singleDispatchBasvuruId');
            const form = document.getElementById('singleDispatchForm');
            if (idInput && form) {
                idInput.value = id;
                form.submit();
            }
        }
    });
}

function toggleAllBulkCompletedModal(isChecked) {
    document.querySelectorAll('.bulk-completed-cb').forEach(cb => {
        cb.checked = isChecked;
    });
}

function syncBulkModalSelectAll() {
    const all = document.querySelectorAll('.bulk-completed-cb');
    const checked = document.querySelectorAll('.bulk-completed-cb:checked');
    const master = document.getElementById('bulkModalSelectAll');
    if (!master) return;
    master.checked = all.length > 0 && checked.length === all.length;
    master.indeterminate = checked.length > 0 && checked.length < all.length;
}

function confirmBulkDispatchToAtddik() {
    if (!window.isKomisyonBaskani) {
        Swal.fire('Yetkisiz İşlem', 'Toplu sevk yetkisi yalnızca Birim Komisyonu Başkanına aittir.', 'warning');
        return;
    }
    const checked = Array.from(document.querySelectorAll('.bulk-completed-cb:checked'));
    if (checked.length === 0) {
        Swal.fire('Uyarı', 'Lütfen ATDDİK\'e sevk edilecek en az bir başvuru seçiniz.', 'warning');
        return;
    }
    const allHaveIstisna = checked.every(cb => cb.dataset.hasIstisna === '1');
    if (!window.isBirimEvrakTeslimAcik && !allHaveIstisna) {
        Swal.fire('Süreç Tamamlanamaz', 'Evrak teslim süresi dolmuştur veya henüz başlamamıştır.', 'warning');
        return;
    }


    const ids = checked.map(cb => cb.value);
    const listModalEl = document.getElementById('bulkCompletedListModal');

    Swal.fire({
        title: 'Toplu ATDDİK\'e Sevk',
        text: `Seçili ${ids.length} adet başvuruyu onaylayıp ATDDİK'e sevk etmek istediğinize emin misiniz?`,
        icon: 'question',
        target: listModalEl || document.body,
        heightAuto: false,
        showCancelButton: true,
        confirmButtonColor: '#1e3c72',
        cancelButtonColor: '#6c757d',
        confirmButtonText: 'Evet',
        cancelButtonText: 'Vazgeç',
        reverseButtons: true
    }).then((result) => {
        if (result.isConfirmed) {
            const idsInput = document.getElementById('bulkDispatchBasvuruIds');
            const form = document.getElementById('bulkDispatchForm');
            if (idsInput && form) {
                idsInput.value = ids.join(',');
                form.submit();
            }
        }
    });
}



// PDF dosya tipi doğrulaması
function validatePdfFile(input) {
    if (!input.files || input.files.length === 0) return;
    const fileName = input.files[0].name;
    const fileExt = fileName.split('.').pop().toLowerCase();
    if (fileExt !== 'pdf') {
        Swal.fire('Hata', "Lütfen imzalı belgeleri PDF formatında yükleyiniz.", 'error');
        input.value = '';
    }
}

// INDEX SAYFASI INIT VE MANTIK


function initializeIndexPage(config) {
    const {
        switchRoleUrl,
        isKomisyon,
        isAtddik,
        hasError,
        antiForgeryToken,
        applicationSuccess,
        isKomisyonBaskani,
        isSecretariatReadOnly,
        isSekreteryaRole,
        isSuperUser = false,
        forceDashboard = false,
        isBirimIncelemeAcik,
        isBirimEvrakTeslimAcik,
        isAtddikTakvimAcik,
        isItirazTakvimAcik,
        notificationsUrl,
        markNotificationReadUrl,
        markAllNotificationsReadUrl
    } = config;

    if (typeof initializeNotifications === 'function') {
        initializeNotifications({
            notificationsUrl,
            markNotificationReadUrl,
            markAllNotificationsReadUrl,
            antiForgeryToken
        });
    }

    // GLOBAL DEĞİŞKENLERİ SET ET
    window.isBasvuruAcik = !!config.isBasvuruAcik;
    window.isDosyaYuklemeAcik = !!config.isDosyaYuklemeAcik;
    window.isKomisyon = !!config.isKomisyon;
    window.isKomisyonBaskani = !!isKomisyonBaskani;
    window.isAtddik = !!isAtddik;
    window.isSecretariatReadOnly = !!isSecretariatReadOnly;
    window.isSekreteryaRole = !!isSekreteryaRole;
    window.isSuperUser = !!isSuperUser;
    window.isBirimIncelemeAcik = !!isBirimIncelemeAcik;
    window.isBirimEvrakTeslimAcik = !!isBirimEvrakTeslimAcik;
    window.isAtddikTakvimAcik = !!isAtddikTakvimAcik;
    window.isItirazTakvimAcik = !!isItirazTakvimAcik;

    // ROL SEÇİCİ VE HESAPLAMA MOTORU
    initializeRoleSelector(switchRoleUrl, antiForgeryToken);


    // GÖRÜNÜM (VIEW) MANTIĞI
    let initialView = 'dashboard';
    const saved = localStorage.getItem('atosis_last_view');

    const komisyonViewsSekreterya = ['dashboard', 'incoming-apps', 'secretariat-commission-decisions', 'help', 'all-users', 'secretariat-commissions', 'process-calendar'];
    const komisyonViewsSuperUser = [...komisyonViewsSekreterya, 'system-dev'];
    const komisyonViewsFull = ['dashboard', 'incoming-apps', 'commission-decisions', 'help', 'all-users', 'secretariat-commissions', 'secretariat-commission-decisions', 'process-calendar', 'baskan-birim-uyeler'];
    const standartViews = ['dashboard', 'new-application', 'user-applications', 'help'];

    const allowedViews = isSuperUser ? komisyonViewsSuperUser
        : isSekreteryaRole ? komisyonViewsSekreterya
            : (isKomisyon || isAtddik) ? komisyonViewsFull
                : standartViews;

    if (config.selectedRolId == 6) {
        allowedViews.push('system-dev', 'incoming-apps', 'secretariat-commission-decisions', 'all-users', 'secretariat-commissions', 'process-calendar');
    }


    if (!forceDashboard && saved && allowedViews.includes(saved)) {
        initialView = saved;
    }

    if (!isKomisyon && !isAtddik && !isSekreteryaRole && !isSuperUser) {
        if (hasError) initialView = 'new-application';
        else if (applicationSuccess) {
            initialView = 'user-applications';
            showApplicationSuccessModal();
        }
    }

    if (window.history && window.history.replaceState) {
        window.history.replaceState({ view: initialView }, '', window.location.pathname);
    }

    window.addEventListener('popstate', function (e) {
        if (e.state && e.state.view) {
            showView(e.state.view, false);
        }
    });

    showView(initialView, false);

    wireCommissionDecisionsFilters();
    wireIncomingAppsFilters();
    wireSekreteryaUsersFilters();
    (function initSekreteryaKomisyonFakulteFilter() {
        var sel = document.getElementById('sekreteryaKomisyonFakulteFilter');
        if (!sel) return;
        sel.addEventListener('change', function () {
            var v = this.value;
            document.querySelectorAll('.sekreterya-komisyon-card').forEach(function (card) {
                if (!v) { card.style.display = 'none'; return; }
                card.style.display = (String(card.getAttribute('data-fakulte-id')) === String(v)) ? '' : 'none';
            });
        });
    })();

    try {
        initializeSearchableSelects();
    } catch (e) { console.error("Arama kutuları yüklenemedi:", e); }

    setTimeout(() => {
        try {
            setupPagination('incomingAppsTable', 'pagination-incoming');
            setupPagination('commissionDecisionsTable', 'pagination-decisions');
            setupPagination('userAppsTable', 'pagination-user');
        } catch (e) { console.error("Sayfalama hatası:", e); }
    }, 200);
}
document.querySelectorAll('.btn-yardimci-edit').forEach(function (btn) {
    btn.addEventListener('click', async function () {
        var id = this.getAttribute('data-id');
        var url = '/Index?handler=SekreteryaYardimciEntry&id=' + encodeURIComponent(id);
        try {
            var res = await fetch(url);
            if (!res.ok) { Swal.fire('Hata', 'Kayıt yüklenemedi.', 'error'); return; }
            var d = await res.json();
            document.getElementById('yardimciEditId').value = d.id;
            document.getElementById('yardimciEditBaslik').value = d.baslik || '';
            document.getElementById('yardimciEditIcerik').value = d.icerik || '';
            document.getElementById('yardimciEditUrl').value = d.url || '';
            var katEl = document.getElementById('yardimciEditKategori');
            if (katEl) katEl.value = d.kategori || 'DUYURU';
            var el = document.getElementById('yardimciEditModal');
            if (el) new bootstrap.Modal(el).show();
        } catch (e) {
            Swal.fire('Hata', 'Bağlantı hatası.', 'error');
        }
    });
});

// Yardımcı Bilgiler Ekle modal sıfırlama
var yardimciAddModalEl = document.getElementById('yardimciAddModal');
if (yardimciAddModalEl) {
    yardimciAddModalEl.addEventListener('show.bs.modal', function () {
        var f = document.getElementById('yardimciAddForm');
        if (f) f.reset();
    });
}


// Sekreterya: Kullanıcı geçmişi
window.openSekreteryaUserHistory = async function (userId) {
    var modalEl = document.getElementById('sekreteryaUserHistoryModal');
    if (!modalEl) return;
    var loadEl = document.getElementById('sekreteryaUserHistoryLoading');
    var contentEl = document.getElementById('sekreteryaUserHistoryContent');
    var titleEl = document.getElementById('sekreteryaUserHistoryTitle');
    if (loadEl) loadEl.style.display = 'block';
    if (contentEl) { contentEl.style.display = 'none'; contentEl.innerHTML = ''; }
    new bootstrap.Modal(modalEl).show();
    try {
        var res = await fetch('/Index?handler=SekreteryaKullaniciBasvuruGecmisi&kullaniciId=' + encodeURIComponent(userId));
        if (!res.ok) { Swal.fire('Hata', 'Veri alınamadı.', 'error'); return; }
        var d = await res.json();
        if (!d.ok) { Swal.fire('Hata', 'Yanıt geçersiz.', 'error'); return; }
        if (titleEl) titleEl.textContent = 'Başvuru geçmişi — ' + (d.adSoyad || '') + ' (' + (d.unvan || '') + ')';

        function sekEsc(s) {
            if (s == null) return '';
            var div = document.createElement('div');
            div.textContent = s;
            return div.innerHTML;
        }

        var html = '';
        if (!d.basvurular || d.basvurular.length === 0) {
            html = '<div class="card border-0 shadow-sm"><div class="card-body text-muted">Kayıtlı başvuru yok.</div></div>';
        } else {
            html += '<div class="table-responsive shadow-sm rounded border bg-white mb-4"><table class="table table-sm table-hover align-middle mb-0"><thead class="table-light"><tr><th>Başvuru</th><th>Dönem</th><th>Durum</th><th class="text-end">Beyan</th><th class="text-end">Onay puanı</th></tr></thead><tbody>';
            d.basvurular.forEach(function (b) {
                html += '<tr><td class="fw-semibold">' + sekEsc(b.basvuruNo) + '</td><td>' + sekEsc(b.donem) + '</td><td><span class="badge bg-secondary">' + sekEsc(b.durum) + '</span></td><td class="text-end">' + sekEsc(b.beyanPuan) + '</td><td class="text-end">' + sekEsc(b.onaylananPuan) + '</td></tr>';
            });
            html += '</tbody></table></div>';
            html += '<p class="small text-muted text-uppercase fw-semibold mb-2 px-1">Dönem bazlı ayrıntılar</p>';
            d.basvurular.forEach(function (b) {
                html += '<div class="card border-0 shadow-sm overflow-hidden"><div class="card-header bg-white border-bottom py-2 d-flex flex-wrap justify-content-between align-items-center gap-2">';
                html += '<span class="fw-semibold">' + sekEsc(b.basvuruNo) + ' <span class="text-muted fw-normal">· ' + sekEsc(b.donem) + '</span></span>';
                html += '<span class="badge bg-primary-subtle text-primary border border-primary-subtle">' + sekEsc(b.durum) + '</span></div>';
                html += '<div class="card-body small"><div class="row g-3">';
                html += '<div class="col-md-6"><dl class="row mb-0"><dt class="col-sm-4 text-muted">Oluşturma</dt><dd class="col-sm-8">' + sekEsc(b.tarih) + '</dd>';
                html += '<dt class="col-sm-4 text-muted">Beyan puan</dt><dd class="col-sm-8">' + sekEsc(b.beyanPuan) + '</dd>';
                html += '<dt class="col-sm-4 text-muted">Onay puanı</dt><dd class="col-sm-8">' + sekEsc(b.onaylananPuan) + '</dd></dl></div>';
                html += '<div class="col-md-6"><dl class="row mb-0"><dt class="col-sm-4 text-muted">Birim oyları</dt><dd class="col-sm-8">' + sekEsc(b.birimOylari || '—') + '</dd>';
                html += '<dt class="col-sm-4 text-muted">ATDDİK oyları</dt><dd class="col-sm-8">' + sekEsc(b.atddikOylari || '—') + '</dd></dl></div>';
                if (b.sonKararAciklama) {
                    html += '<div class="col-12"><div class="alert alert-light border small mb-0 py-2"><strong>Son karar özeti:</strong> ' + sekEsc(b.sonKararAciklama) + '</div></div>';
                }
                html += '<div class="col-12"><p class="fw-semibold mb-1">İşlem notları</p>';
                if (!b.notlar || b.notlar.length === 0) {
                    html += '<p class="text-muted mb-0">Not yok.</p>';
                } else {
                    html += '<ul class="list-group list-group-flush border rounded">';
                    b.notlar.forEach(function (n) {
                        html += '<li class="list-group-item px-3 py-2"><span class="text-muted me-2">' + sekEsc(n.tarih) + '</span>' + sekEsc(n.mesaj || '') + '</li>';
                    });
                    html += '</ul>';
                }
                html += '</div></div></div></div>';
            });
        }
        if (contentEl) contentEl.innerHTML = html;
        if (loadEl) loadEl.style.display = 'none';
        if (contentEl) contentEl.style.display = 'block';
    } catch (e) {
        Swal.fire('Hata', 'Bağlantı sorunu.', 'error');
    }
};

// Sekreterya: Fakülte karar tablosu
window.loadSekreteryaFacultyKararlar = async function (fakulteId, tur, fakulteAd) {
    var panel = document.getElementById('sekreteryaFacultyKararPanel');
    var tbody = document.getElementById('sekreteryaFacultyKararTbody');
    var baslik = document.getElementById('sekreteryaFacultyKararBaslik');
    if (!panel || !tbody) return;
    panel.style.display = 'block';
    tbody.innerHTML = '<tr><td colspan="8" class="text-muted">Yükleniyor…</td></tr>';
    var turLabel = tur === 'atddik' ? 'ATDDİK' : 'Birim komisyonu';
    if (baslik) baslik.textContent = (fakulteAd || '') + ' — ' + turLabel + ' kararları';

    function sekEsc(s) {
        if (s == null) return '';
        var div = document.createElement('div');
        div.textContent = s;
        return div.innerHTML;
    }

    try {
        var url = '/Index?handler=SekreteryaKomisyonKararlari&fakulteId=' + encodeURIComponent(fakulteId) + '&tur=' + encodeURIComponent(tur);
        var res = await fetch(url);
        var data = await res.json();
        tbody.innerHTML = '';
        if (!data.ok || !data.rows || data.rows.length === 0) {
            tbody.innerHTML = '<tr><td colspan="8" class="text-muted">' + sekEsc(data.message || 'Kayıt yok.') + '</td></tr>';
            return;
        }
        data.rows.forEach(function (r) {
            var tr = document.createElement('tr');
            function addTextCell(t) { var td = document.createElement('td'); td.textContent = t != null ? String(t) : ''; tr.appendChild(td); }
            var tdNo = document.createElement('td');
            tdNo.innerHTML = '<strong>' + sekEsc(r.basvuruNo) + '</strong>';
            tr.appendChild(tdNo);
            addTextCell(r.basvuruSahibi);
            addTextCell(r.donem);
            var tdUye = document.createElement('td');
            tdUye.className = 'small';
            tdUye.innerHTML = r.uyeKararlari || '';
            tr.appendChild(tdUye);
            addTextCell(r.baskanKarari);
            addTextCell(r.sonDurum);
            addTextCell(r.beyanPuan);
            addTextCell(r.onaylananPuan);
            tbody.appendChild(tr);
        });
    } catch (e) {
        tbody.innerHTML = '<tr><td colspan="8" class="text-danger">Yükleme hatası.</td></tr>';
    }
};

// Komisyon Kararları (Sekreterya) dropdown
(function initSekreteryaKararDropdowns() {
    var fSel = document.getElementById('sekreteryaKararFakulteSel');
    var tSel = document.getElementById('sekreteryaKararTurSel');
    var btn = document.getElementById('sekreteryaKararListeleBtn');
    if (!fSel || !tSel || !btn) return;
    function syncTur() {
        var opt = fSel.options[fSel.selectedIndex];
        if (!opt || !fSel.value) {
            tSel.disabled = true;
            tSel.value = '';
            btn.disabled = true;
            return;
        }
        var hb = opt.getAttribute('data-has-birim') === '1';
        var ha = opt.getAttribute('data-has-atddik') === '1';
        tSel.disabled = false;
        var oBirim = tSel.querySelector('option[value="birim"]');
        var oAt = tSel.querySelector('option[value="atddik"]');
        if (oBirim) { oBirim.disabled = !hb; if (!hb && tSel.value === 'birim') tSel.value = ''; }
        if (oAt) { oAt.disabled = !ha; if (!ha && tSel.value === 'atddik') tSel.value = ''; }
        btn.disabled = !tSel.value;
    }
    fSel.addEventListener('change', syncTur);
    tSel.addEventListener('change', function () { btn.disabled = !fSel.value || !tSel.value; });
    btn.addEventListener('click', function () {
        var fid = parseInt(fSel.value, 10);
        var tur = tSel.value;
        var ad = fSel.options[fSel.selectedIndex] ? fSel.options[fSel.selectedIndex].text : '';
        window.loadSekreteryaFacultyKararlar(fid, tur, ad);
    });
})();

// BİLDİRİM SİSTEMİ
function initializeNotifications(config) {
    const bellBtn = document.getElementById('notificationBellBtn');
    const dropdown = document.getElementById('notificationDropdown');
    const listEl = document.getElementById('notificationList');
    const badgeEl = document.getElementById('notificationBadge');
    const markAllBtn = document.getElementById('markAllReadBtn');
    const wrapper = document.getElementById('notificationWrapper');

    if (!bellBtn || !dropdown || !listEl) return;

    const formatDate = (val) => {
        if (!val) return '';
        const d = new Date(val);
        return d.toLocaleDateString('tr-TR') + ' ' + d.getHours().toString().padStart(2, '0') + ':' + d.getMinutes().toString().padStart(2, '0');
    };

    const renderNotifications = (items) => {
        if (!items || items.length === 0) {
            listEl.innerHTML = '<div class="notification-empty">Bildirim bulunmuyor.</div>';
            return;
        }
        listEl.innerHTML = items.map(n => {
        const safeView = escapeHtml(n.hedefView || 'dashboard');
        const safeId = Number(n.id) || 0;
        const safeBasvuruId = n.basvuruId ? Number(n.basvuruId) : 'null';
        return `
            <div class="notification-item ${n.okunduMu ? '' : 'unread'}"
                 onclick="handleNotificationItemClick(${safeId}, '${safeView}', ${safeBasvuruId})">
                <div class="notification-item-title">${escapeHtml(n.baslik || 'Bildirim')}</div>
                <div class="notification-item-message">${escapeHtml(n.mesaj || '')}</div>
                <div class="notification-item-time">${escapeHtml(formatDate(n.tarih))}</div>
            </div>`;
    }).join('');
    };

    // Çanı tıklayınca aç/kapat
    const loadNotifications = () => {
        fetch(config.notificationsUrl)
            .then(r => r.json())
            .then(data => {
                if (data.success) {
                    renderNotifications(data.notifications);
                    if (data.unreadCount > 0) {
                        badgeEl.textContent = data.unreadCount;
                        badgeEl.classList.remove('d-none');
                    } else {
                        badgeEl.classList.add('d-none');
                    }
                }
            }).catch(err => console.error("Bildirim yükleme hatası:", err));
    };

    // Sayfa açıldığında bildirim sayısını hemen çek
    loadNotifications();

    // Çanı tıklayınca aç/kapat
    bellBtn.addEventListener('click', function (e) {
        e.preventDefault();
        e.stopPropagation();

        const isHidden = dropdown.classList.contains('d-none');

        if (isHidden) {
            dropdown.classList.remove('d-none');
            bellBtn.classList.add('active');
            loadNotifications();
        } else {
            dropdown.classList.add('d-none');
            bellBtn.classList.remove('active');
        }
    });

    // Panel açıkken içine tıklanırsa kapanmasın
    dropdown.addEventListener('click', function (e) {
        e.stopPropagation();
    });

    // Dışarı tıklandığında kapatma
    document.addEventListener('click', function (e) {
        if (!dropdown.classList.contains('d-none')) {
            dropdown.classList.add('d-none');
            bellBtn.classList.remove('active');
        }
    });

    if (markAllBtn) {
        markAllBtn.onclick = function (e) {
            e.preventDefault();
            e.stopPropagation();
            const fd = new FormData();
            fd.append('__RequestVerificationToken', config.antiForgeryToken);
            fetch(config.markAllNotificationsReadUrl, { method: 'POST', body: fd })
                .then(() => {
                    badgeEl.classList.add('d-none');
                    // Mevcut listedeki unread classlarını kaldır
                    document.querySelectorAll('.notification-item.unread').forEach(el => el.classList.remove('unread'));
                });
        };
    }
}

function escapeHtml(text) {
    if (text === null || text === undefined) return '';
    return String(text)
        .replace(/&/g, '&amp;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;')
        .replace(/"/g, '&quot;')
        .replace(/'/g, '&#39;');
}

function safeHref(url) {
    if (!url) return '#';
    const trimmed = String(url).trim();
    if (/^(\/(?!\/)|https?:\/\/)/i.test(trimmed)) return escapeHtml(trimmed);
    return '#';
}

function initializeRoleSelector(switchRoleUrl, antiForgeryToken) {
    const roleSelector = document.getElementById('roleSelector');
    if (roleSelector) {
        roleSelector.addEventListener('change', async function () {
            const selectedRolId = parseInt(this.value);
            try {
                // Rol değişirken son görüntülenen view bilgisini sıfırla
                try { localStorage.removeItem('atosis_last_view'); } catch (e) {}

                const response = await fetch(switchRoleUrl, {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': antiForgeryToken
                    },
                    body: JSON.stringify({ rolId: selectedRolId })
                });
                const data = await response.json();
                if (data.success) window.location.reload();
                else alert(data.message || 'Hata');
            } catch (error) {
                console.error('Hata:', error);
            }
        });
    }
}



function validateFile(input) {
    const allowedExtensions = ['pdf', 'jpg', 'jpeg', 'png'];
    if (input.files) {
        for (let i = 0; i < input.files.length; i++) {
            const fileName = input.files[i].name;
            const fileExt = fileName.split('.').pop().toLowerCase();
            if (!allowedExtensions.includes(fileExt)) {
                Swal.fire('Hata', "Hatalı dosya: " + fileName + "\nSadece PDF, JPG veya PNG yükleyiniz.", 'error');
                input.value = '';
                return;
            }
        }
    }
}

function validatePdfFile(input) {
    if (!input.files || input.files.length === 0) {
        return;
    }

    const fileName = input.files[0].name;
    const fileExt = fileName.split('.').pop().toLowerCase();
    if (fileExt !== 'pdf') {
        Swal.fire('Hata', "Sadece PDF formatında dosya yükleyebilirsiniz.", 'error');
        input.value = '';
    }
}

function showApplicationSuccessModal() {
    if (typeof Swal === 'undefined') return;
    Swal.fire({
        icon: 'success',
        title: 'Başarılı',
        text: 'Başvurunuz ve gerekli belgeleriniz başarıyla sisteme iletildi.',
        confirmButtonText: 'Tamam'
    });
}



// Puan Edit alanını açıp kapatan yardımcı fonksiyon
function toggleScoreEdit() {
    if (
        window.isAtddik &&
        !window.isAtddikTakvimAcik &&
        !window.isItirazTakvimAcik
    ) {
        if (typeof Swal !== 'undefined') {
            Swal.fire('İşlem yapılamaz', 'ATDDİK değerlendirme takvimi dışındasınız.', 'info');
        }
        return;
    }

    const group = document.getElementById('scoreEditInputGroup');
    if (group.style.display === "none") {
        group.style.display = "block";
    } else {
        group.style.display = "none";
    }
}
function deleteFile(fileId, btnElement) {
    Swal.fire({
        title: 'Dosyayı Sil?',
        text: "Bu dosyayı silmek istediğinize emin misiniz?",
        icon: 'warning',
        showCancelButton: true,
        confirmButtonColor: '#d33',
        cancelButtonColor: '#3085d6',
        confirmButtonText: 'Evet',
        cancelButtonText: 'İptal'
    }).then((result) => {
        if (result.isConfirmed) {
            const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value;
            const formData = new FormData();
            formData.append('dosyaId', fileId);
            if (token) formData.append('__RequestVerificationToken', token);

            fetch('/Index?handler=DeleteFile', {
                method: 'POST',
                body: formData
            })
                .then(r => r.json())
                .then(res => {
                    if (res.success) {
                        btnElement.closest('.file-item').remove();
                        Swal.fire('Silindi!', 'Dosya başarıyla silindi.', 'success');
                    } else {
                        Swal.fire('Hata', 'Silme işlemi başarısız.', 'error');
                    }
                })
                .catch(err => Swal.fire('Hata', 'İşlem sırasında hata oluştu.', 'error'));
        }
    });
}

function openReviewModal(id, options) {
    options = options || {};
    window.__fileReviseLocked = false;
    window.__currentReviewHasBirimIstisna = false;
    window.__currentReviewHasAtddikIstisna = false;

    var modalEl = document.getElementById('reviewModal');
    var myModal = bootstrap.Modal.getOrCreateInstance(modalEl, { focus: false });
    myModal.show();

    document.getElementById('modalLoading').style.display = 'block';
    document.getElementById('modalContent').style.display = 'none';
    document.getElementById('modalActions').style.display = 'none';

    if (document.getElementById('rejectId')) document.getElementById('rejectId').value = id;
    if (document.getElementById('reviseId')) document.getElementById('reviseId').value = id;
    if (document.getElementById('approveId')) document.getElementById('approveId').value = id;

    fetch('/Index?handler=ApplicationDetails&id=' + id)
        .then(response => response.json())
        .then(data => {
            window.__currentReviewHasBirimIstisna = !!data.hasBirimIstisna;
            window.__currentReviewHasAtddikIstisna = !!data.hasAtddikIstisna;
            if (options.externalLock === 'birim-takvim' && window.__currentReviewHasBirimIstisna) {
                options.externalLock = null;
            }
            if (options.externalLock === 'atddik-takvim' && window.__currentReviewHasAtddikIstisna) {
                options.externalLock = null;
            }

            const nameEl = document.getElementById('mdlName');
            if (nameEl) nameEl.textContent = data.adSoyad;

            const beyanEl = document.getElementById('mdlBeyanPuan');
            if (beyanEl) {
                beyanEl.textContent = data.beyanPuan || '0.00';
            }
            const scoreEl = document.getElementById('mdlScore');
            if (scoreEl) {
                scoreEl.textContent = (data.onaylananPuan !== null && data.onaylananPuan !== undefined && data.onaylananPuan !== "")
                    ? data.onaylananPuan
                    : (data.beyanPuan || '0.00');
            }

            const objectionPanel = document.getElementById('objectionTextPanel');
            const objectionText = document.getElementById('mdlObjectionReason');
            const atddikSection = document.getElementById('atddikDecisionSection');
            const atddikInput = document.getElementById('atddikDecisionNote');
            const atddikView = document.getElementById('mdlRejectReasonText');

            // İtiraz Gerekçesi İşlemi (Varsa personelin itiraz notunu gösterir)
            if (data.durumId === 7 && data.itirazGerekcesi && window.isAtddik === true) {
                if (objectionPanel) objectionPanel.classList.remove('d-none');
                if (objectionText) objectionText.textContent = data.itirazGerekcesi;
            } else {
                if (objectionPanel) objectionPanel.classList.add('d-none');
            }


            if (window.isAtddik === true && atddikSection) {
                if (data.durumId === 4 && data.aciklama && data.aciklama.trim() !== "") {
                    atddikSection.classList.remove('d-none'); 
                    if (atddikView) {
                        atddikView.classList.remove('d-none');
                        atddikView.textContent = data.aciklama; 
                    }
                    if (atddikInput) atddikInput.classList.add('d-none');
                }
                else {
                    atddikSection.classList.add('d-none');
                    if (atddikView) atddikView.classList.add('d-none');
                }
            } else if (atddikSection) {
                atddikSection.classList.add('d-none');
            }

            // OY DAĞILIMI BAŞLIĞINI GÜNCELLE
            const vLabel = document.getElementById('votingLabel');
            if (vLabel) {
                vLabel.textContent = window.isAtddik ? "ATDDİK Oy Dağılımı" : "Birim Komisyonu Oy Dağılımı";
            }


            // Oy Özeti
            const votingSummary = document.getElementById('votingSummary');
            if (votingSummary && data.oylamaOzeti) {
                votingSummary.classList.remove('d-none');
                const sOnay = document.getElementById('statOnay'); if (sOnay) sOnay.textContent = data.oylamaOzeti.onay;
                const sRed = document.getElementById('statRed'); if (sRed) sRed.textContent = data.oylamaOzeti.red;
                const sRevize = document.getElementById('statRevize'); if (sRevize) sRevize.textContent = data.oylamaOzeti.revize;
            }


            // Üyenin kendi kararını göster
            const statusBadge = document.getElementById('mdlStatusBadge');
            if (statusBadge) {
                if (data.uyeKarari) {
                    statusBadge.classList.remove('d-none');
                    statusBadge.innerHTML = "Sizin kararınız: <span class='fw-bold'>" + escapeHtml(data.uyeKarari) + "</span>";
                } else {
                    statusBadge.classList.add('d-none');
                }
            }

            // ATDDİK PUAN REVİZE ALANINI DOLDUR 
            const inputPuan = document.getElementById('mdlOnaylananPuan');
            const birimPuanEtiketi = document.getElementById('mdlBirimPuan');

            if (inputPuan) {
                inputPuan.value = (data.onaylananPuan && data.onaylananPuan !== "0.00")
                    ? data.onaylananPuan
                    : data.beyanPuan;
            }
            if (birimPuanEtiketi) {
                birimPuanEtiketi.textContent = data.beyanPuan;
            }

            // Kilitleme ve Buton Mantığı
            var revizeBeklemeKilidi = options.incomingStatusId === 5;
            var modalProcessedMsg = document.getElementById('modalProcessedMsg');
            var modalActions = document.getElementById('modalActions');

            const takvimUyariHtml = (metin) =>
                "<div class=\"alert alert-danger py-2 small mb-0\"><i class=\"bi bi-calendar-x me-2\"></i> " + metin + "</div>";

            if (data.uyeKarari) {
                modalEl.classList.add('readonly-mode');
                if (modalProcessedMsg) {
                    modalProcessedMsg.classList.remove('d-none');
                    modalProcessedMsg.innerHTML = "<i class='bi bi-lock-fill me-1'></i> Bu başvuru için zaten oy verdiniz. Tekrar değerlendirme yapamazsınız.";
                }
                if (modalActions) modalActions.style.display = 'none';
                const sp = document.getElementById('atddikScoreEdit');
                if (sp) sp.style.display = 'none';
            } else if (revizeBeklemeKilidi) {
                modalEl.classList.add('readonly-mode');
                if (modalActions) modalActions.style.display = 'none';
                const sp = document.getElementById('atddikScoreEdit');
                if (sp) sp.style.display = 'none';
            } else {
                if (modalProcessedMsg) {
                    modalProcessedMsg.classList.add('d-none');
                    modalProcessedMsg.innerHTML = '';
                }
                document.getElementById('modalActions').style.display = 'flex';
                const sp = document.getElementById('atddikScoreEdit');
                if (sp && window.isAtddik) sp.style.display = '';
            }

            // Sekreterya Kısıtlaması
            if (window.isSecretariatReadOnly) {
                if (modalActions) modalActions.style.display = 'none';
                if (modalProcessedMsg) {
                    modalProcessedMsg.classList.remove('d-none');
                    modalProcessedMsg.innerHTML = "<i class='bi bi-eye me-1'></i> Sekreterya: başvurular salt okunur görüntülenir.";
                }
                modalEl.classList.add('readonly-mode');
                const sp = document.getElementById('atddikScoreEdit');
                if (sp) sp.style.display = 'none';
            }

            // Takvim / birim durum kilidi (checkStatusAndOpenModal → options.externalLock), fetch tamamlandıktan sonra — footer'ı tekrar açmaz
            if (options.externalLock && !data.uyeKarari && !revizeBeklemeKilidi) {
                modalEl.classList.add('readonly-mode');
                if (modalActions) modalActions.style.display = 'none';
                const extMsg = {
                    'atddik-takvim': 'ATDDİK değerlendirme takvimi dışındasınız.',
                    'birim-takvim': 'Birim komisyonu inceleme takvimi kapalıdır.',
                    'birim-oy-tamam': 'Bu başvuru üzerindeki Birim oylaması tamamlanmıştır.'
                }[options.externalLock];
                if (modalProcessedMsg && extMsg) {
                    modalProcessedMsg.classList.remove('d-none');
                    modalProcessedMsg.innerHTML = takvimUyariHtml(extMsg);
                }
                if (options.externalLock === 'atddik-takvim') {
                    const sp = document.getElementById('atddikScoreEdit');
                    if (sp) sp.style.display = 'none';
                }
            }

            window.__fileReviseLocked =
                options.externalLock === 'atddik-takvim' ||
                options.externalLock === 'birim-takvim' ||
                options.externalLock === 'birim-oy-tamam' ||
                !!data.uyeKarari ||
                revizeBeklemeKilidi ||
                window.isSecretariatReadOnly;

            renderKomisyonFaaliyetVeDosyalar(data);

            // Yükleme bitti, modal içeriğini göster
            document.getElementById('modalLoading').style.display = 'none';
            document.getElementById('modalContent').style.display = 'flex';
        })
        .catch(err => {
            console.error("Hata oluştu:", err);
            document.getElementById('modalLoading').innerHTML = "Veriler yüklenemedi!";
        });
}
function getBadgeClass(durumId) {
    if (durumId === 3) return 'bg-success';
    else if (durumId === 4) return 'bg-danger';
    else if (durumId === 5) return 'bg-warning text-dark';
    else if (durumId === 1) return 'bg-primary';
    else return 'bg-secondary';
}
function openUserModal(id) {
    window.__currentUserBasvuruId = id;
    var modalElement = document.getElementById('userDetailModal');
    var myModal = bootstrap.Modal.getOrCreateInstance(modalElement, { focus: false });
    myModal.show();

    document.getElementById('userModalLoading').style.display = 'block';
    document.getElementById('userModalContent').style.display = 'none';

    // İlk sekmeye odakla (Dosyalarım sekmesi)
    var firstTabEl = document.querySelector('#userTabs button[data-bs-target="#view-files"]');
    if (firstTabEl) {
        var tab = new bootstrap.Tab(firstTabEl);
        tab.show();
    }

    fetch('/Index?handler=ApplicationDetails&id=' + id)
        .then(response => response.json())
        .then(data => {
            // Temel Bilgiler (Dönem, Puan, Durum)
            document.getElementById('usrDonem').textContent = data.donem;

            const scoreEl = document.getElementById('usrScore');
            const pointAlert = document.getElementById('pointRevisedAlert');

            if (data.isPointRevised) {
                // Puan revize edilmişse: Yeni puanı yeşil göster ve mavi kutuyu detaylandır
                if (scoreEl) {
                    scoreEl.textContent = data.onaylananPuan;
                    scoreEl.classList.add('text-success');
                }
                if (pointAlert) {
                    pointAlert.classList.remove('d-none');
                    // Kullanıcıya eski ve yeni puanı kıyaslayan detaylı mesaj
                    pointAlert.innerHTML = `
                    <div class="alert alert-info border-0 shadow-sm p-3 d-flex align-items-center" style="background-color: #e7f3ff; border-left: 5px solid #007bff !important;">
                        <i class="bi bi-info-circle-fill fs-4 text-primary me-3"></i>
                        <div style="font-size: 13px; color: #004085; line-height: 1.4;">
                            <strong>Puan Revize Bilgisi:</strong> <br>
                            Beyan ettiğiniz <strong>${escapeHtml(data.beyanPuan)}</strong> puanı, ATDDİK komisyonu tarafından incelenmiş ve 
                            nihai olarak <strong>${escapeHtml(data.onaylananPuan)}</strong> şeklinde güncellenmiştir.
                        </div>
                    </div>`;
                }
            } else {
                // Puan revize edilmemişse: Normal beyan puanını göster ve kutuyu gizle
                if (scoreEl) {
                    scoreEl.textContent = data.beyanPuan;
                    scoreEl.classList.remove('text-success');
                }
                if (pointAlert) {
                    pointAlert.classList.add('d-none');
                    pointAlert.innerHTML = ""; 
                }
            }

            const badge = document.getElementById('usrStatusBadge');
            if (badge) {
                badge.textContent = data.durum;
                badge.className = 'badge fs-6 ' + getBadgeClass(data.durumId);
            }

            // Elementleri Tanımla (HATA BURADAYDI, TÜMÜNÜ TANIMLADIK)
            const feedbackArea = document.getElementById('revisionFeedbackArea');
            const noteText = document.getElementById('usrKomisyonNote');
            const feedbackTitle = document.getElementById('usrFeedbackTitle');
            const userObjArea = document.getElementById('userObjectionArea');
            const userObjNote = document.getElementById('usrObjectionNote');
            const editTabLi = document.getElementById('editTabLi');
            const resubmitInfoBox = document.getElementById('resubmitInfoBox');
            const resubmitTargetText = document.getElementById('resubmitTargetText');

            // İTİRAZ GEREKÇESİ KONTROLÜ
            // Kullanıcı kendi itirazını her zaman görmeli (Durum 7 ise)
            if (data.durumId === 7 && data.itirazGerekcesi) {
                if (userObjArea) userObjArea.style.display = 'block';
                if (userObjNote) userObjNote.textContent = data.itirazGerekcesi;
                userObjNote.style.border = "1px solid #fed7aa";
                userObjNote.style.borderLeft = "4px solid #ea580c";
            } else {
                if (userObjArea) userObjArea.style.display = 'none';
            }

            // 4. KRİTİK KONTROL: Revize talebi ATDDİK'ten mi geldi ve dosya bazlı not var mı?
            const hasFileNotes = Array.isArray(data.dosyalar) &&
                data.dosyalar.some(f => f.revizeNotu && f.revizeNotu.trim() !== "");

            const isAtddikProcess = data.aciklama
                ? data.aciklama.includes("(ATDDİK)")
                : (data.gecmis && data.gecmis.some(g => g.durumId === 5 && g.mesaj && g.mesaj.includes("(ATDDİK)")));

            const isItemBasedRevision = (data.durumId === 5 && hasFileNotes);

            // 5. REVİZE/RED NOTU GÖSTERİMİ
            if (data.durumId === 4) {
                if (feedbackArea) feedbackArea.style.display = 'block';
                if (feedbackTitle) feedbackTitle.textContent = 'Red Nedeni';
                if (noteText) noteText.textContent = data.aciklama || "Red açıklaması bulunamadı.";
            } else if (data.durumId === 5) {
                if (isItemBasedRevision) {
                    // Hem ATDDİK hem Birim belge bazlı revizesinde genel kutu gizlenir, notlar dosyaların altında görünür
                    if (feedbackArea) feedbackArea.style.display = 'none';
                } else {
                    if (feedbackArea) {
                        feedbackArea.style.display = 'block';
                        if (feedbackTitle) feedbackTitle.textContent = 'Revize Notu';
                        if (noteText) {
                            noteText.innerHTML = data.aciklama
                                ? `<div class="fw-bold"><i class="bi bi-person-check-fill me-2"></i>${escapeHtml(data.aciklama)}</div>`
                                : "Komisyon açıklaması bulunamadı.";
                        }
                    }
                }
            } else {
                if (feedbackArea) feedbackArea.style.display = 'none';
            }

            renderUserFaaliyetVeDosyalar(data, isItemBasedRevision);

            const canUserEditSelf = (window.isBasvuruAcik || window.isDosyaYuklemeAcik) && data.durumId === 1;
            const canUserEditRevise = data.durumId === 5 && (window.isBasvuruAcik || window.isDosyaYuklemeAcik);
            if (canUserEditRevise || canUserEditSelf) {
                if (editTabLi) editTabLi.style.display = 'block';
                if (resubmitInfoBox && resubmitTargetText) {
                    resubmitInfoBox.classList.remove('d-none');

                    if (canUserEditSelf) {
                        resubmitTargetText.innerHTML = "<strong>Bilgi:</strong> Başvuru süreci devam ettiği için bilgilerinizi ve dosyalarınızı güncelleyebilirsiniz.";
                        resubmitInfoBox.className = "alert alert-primary d-flex align-items-center mb-3 py-2";
                    } else if (isAtddikProcess) {
                        resubmitTargetText.innerHTML = "<strong>Bilgi:</strong> Revize talebi <u>ATDDİK</u> tarafından yapılmıştır.";
                        resubmitInfoBox.className = "alert alert-warning d-flex align-items-center mb-3 py-2";
                    } else {
                        resubmitTargetText.innerHTML = "<strong>Bilgi:</strong> Revize talebi <u>Birim Komisyonu</u> tarafından yapılmıştır.";
                        resubmitInfoBox.className = "alert alert-info d-flex align-items-center mb-3 py-2";
                    }
                }
                document.getElementById('reviseAppId').value = data.id;
                document.getElementById('reviseScoreInput').value = data.beyanPuan;

                renderUserFilesWithNotes(data.dosyalar, 'editFilesList', true, isItemBasedRevision);
            } else {
                if (editTabLi) editTabLi.style.display = 'none';
                if (resubmitInfoBox) resubmitInfoBox.classList.add('d-none');
            }

            // Yükleme Bitti
            document.getElementById('userModalLoading').style.display = 'none';
            document.getElementById('userModalContent').style.display = 'flex';
        })
        .catch(err => {
            console.error("JS Hatası:", err);
            document.getElementById('userModalLoading').innerHTML = '<div class="alert alert-danger">Veri işlenirken bir hata oluştu.</div>';
        });
}

function renderUserFilesWithNotes(files, containerId, canDelete = false, isItemBasedRevision = false) {
    const container = document.getElementById(containerId);
    const generalSection = document.getElementById('generalFileUploadSection');
    if (!container) return;
    container.innerHTML = "";

    // Hem ATDDİK hem Birim belge bazlı revizesinde genel dosya ekleme kısmını gizle
    if (isItemBasedRevision && generalSection) {
        generalSection.style.display = 'none';
    } else if (generalSection) {
        generalSection.style.display = 'block';
    }

    if (!files || files.length === 0) {
        container.innerHTML = "<div class='text-muted small p-2'>Yüklü dosya bulunamadı.</div>";
        return;
    }

    files.forEach(f => {
        const hasNote = f.revizeNotu && f.revizeNotu.trim() !== "";
        let actionBtnHtml = "";

        if (canDelete) {
            if (isItemBasedRevision && hasNote) {
                actionBtnHtml = `
                    <div class="d-flex flex-column align-items-end">
                        <input type="file" name="replaceFile_${f.id}" id="input_${f.id}" class="d-none" accept=".pdf,.jpg,.jpeg,.png"
                               onchange="document.getElementById('status_${f.id}').innerText = 'Seçildi: ' + this.files[0].name">
                        <button type="button" class="btn btn-sm btn-warning fw-bold d-flex align-items-center gap-1"
                                onclick="document.getElementById('input_${f.id}').click()" style="white-space: nowrap;">
                            <i class="bi bi-upload"></i> Yeni Dosyayı Seç
                        </button>
                        <span id="status_${f.id}" class="text-success fw-bold mt-1" style="font-size:9px;"></span>
                    </div>`;
            } else if (!isItemBasedRevision) {
                actionBtnHtml = `<button type="button" class="btn btn-sm btn-outline-danger" onclick="deleteFile(${f.id}, this)"><i class="bi bi-trash"></i></button>`;
            }
        }

        const item = document.createElement('div');
        item.className = `file-item border p-3 mb-3 rounded shadow-sm ${hasNote ? 'border-warning' : ''}`;
        item.style.backgroundColor = "#fff";
        item.style.display = "block"; 

        item.innerHTML = `
            <!-- ÜST SATIR: İkon, İsim ve Butonlar -->
            <div class="d-flex justify-content-between align-items-center w-100" style="gap: 10px;">
                <div class="d-flex align-items-center overflow-hidden flex-grow-1">
                    <i class="bi ${hasNote ? 'bi-exclamation-circle-fill text-warning' : 'bi-file-earmark-check text-primary'} fs-4 me-2 flex-shrink-0"></i>
                   <span class="fw-medium text-dark text-truncate small" title="${escapeHtml(f.dosyaAdi)}">${escapeHtml(f.dosyaAdi)}</span>
                </div>
                <div class="d-flex gap-2 align-items-center flex-shrink-0">
                   <a href="${safeHref(f.dosyaYolu)}" target="_blank" rel="noopener noreferrer" class="btn btn-sm btn-outline-primary py-1"><i class="bi bi-eye"></i></a>
                    ${actionBtnHtml}
                </div>
            </div>

            <!-- ALT SATIR: Revize Notu (Varsa) -->
            ${hasNote ? `
    <div class="mt-3 p-3 rounded" style="background-color: #fffbeb; border-left: 5px solid #ffc107; width: 100%; display: block; clear: both;">
        <div class="fw-bold text-dark mb-1" style="font-size:12px;">
            <i class="bi bi-chat-left-text-fill me-1 text-warning"></i> Revize Notu / İşlemi Yapan:
        </div>
        <div class="text-dark" style="line-height:1.5; font-size: 13px;">
            ${escapeHtml(f.revizeNotu)}
        </div>
    </div>` : ''}
        `;
        container.appendChild(item);
    });
}


function updateAtddikPuan() {
    if (window.isAtddik && !window.isAtddikTakvimAcik && !window.isItirazTakvimAcik) {
        Swal.fire('İşlem yapılamaz', 'ATDDİK değerlendirme takvimi dışındasınız.', 'error');
        return;
    }
    const basvuruId = document.getElementById('approveId').value;
    const yeniPuanInput = document.getElementById('mdlOnaylananPuan');
    const yeniPuan = yeniPuanInput.value;
    const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value;

    if (!yeniPuan || yeniPuan < 0) {
        Swal.fire('Hata', 'Lütfen geçerli bir puan giriniz.', 'error');
        return;
    }

    Swal.fire({ title: 'Puan Güncelleniyor...', allowOutsideClick: false, didOpen: () => { Swal.showLoading(); } });

    fetch('/Index?handler=UpdateAtddikReview', {
        method: 'POST',
        headers: { 'Content-Type': 'application/x-www-form-urlencoded', 'RequestVerificationToken': token },
        body: `basvuruId=${basvuruId}&onayPuan=${yeniPuan}`
    })
        .then(r => r.json())
        .then(res => {
            Swal.close();
            if (res.success) {
                let temizPuan = yeniPuan.replace(',', '.');
                const sayısalPuan = Math.round(parseFloat(temizPuan) * 100) / 100;
                const formatliPuan = sayısalPuan.toFixed(2);
                // Modaldaki büyük puanı güncelle
                const mdlScore = document.getElementById('mdlScore');
                if (mdlScore) mdlScore.textContent = formatliPuan;

                const actionButton = document.querySelector(`#incomingAppsTable button[onclick*="'${basvuruId}'"]`);
                if (actionButton) {
                    const row = actionButton.closest('tr');
                    if (row) {
                        row.cells[3].innerHTML = `<span class="badge bg-info text-dark">Puan Güncellendi</span>`;
                        row.cells[4].textContent = formatliPuan;
                        row.cells[4].className = "fw-bold text-primary";
                    }
                }

                Swal.fire({ icon: 'success', title: 'Başarılı', text: 'Puan hassasiyetle güncellendi ve tabloya yansıtıldı.', timer: 1500, showConfirmButton: false });
                document.getElementById('scoreEditInputGroup').style.display = 'none';
            } else {
                Swal.fire('Hata', res.message, 'error');
            }
        })
        .catch(err => {
            Swal.close();
            Swal.fire('Hata', 'Sunucu bağlantısında sorun oluştu.', 'error');
        });
}

function submitDecision(type) {
    if (window.isSecretariatReadOnly) {
        Swal.fire('Bilgi', 'Sekreterya rolü komisyon kararı veya puan güncellemesi yapamaz.', 'info');
        return;
    }
    if (
        window.isAtddik === true &&
        !window.isAtddikTakvimAcik &&
        !window.isItirazTakvimAcik
    ) {
        Swal.fire('Hata', 'ATDDİK değerlendirme takvimi dışındasınız.', 'error');
        return;
    }
    if (window.isAtddik !== true && !window.isBirimIncelemeAcik) {
        Swal.fire('Hata', 'Birim inceleme takvimi kapalıdır.', 'error');
        return;
    }
    if (type === 'reject' && window.isAtddik !== true) {
        Swal.fire('Bilgi', 'Birim komisyonu reddetme kararı veremez.', 'info');
        return;
    }

    // 1. ATDDİK Reddetme Penceresi
    if (type === 'reject' && window.isAtddik === true) {
        const modalEl = document.getElementById('reviewModal');

        Swal.fire({
            title: 'Reddetme Gerekçesi',
            input: 'textarea',
            inputLabel: 'Lütfen başvuruyu reddetme nedeninizi detaylıca yazınız.',
            inputPlaceholder: 'Red gerekçesini buraya giriniz...',
            showCancelButton: true,
            confirmButtonText: 'Reddet',
            cancelButtonText: 'Vazgeç',
            confirmButtonColor: '#d33',
            reverseButtons: true,
            target: modalEl,
            backdrop: true,
            heightAuto: false,
            didOpen: () => {
                const input = Swal.getInput();
                if (input) input.focus();
            },
            inputValidator: (value) => {
                if (!value || value.trim().length < 10) {
                    return 'Lütfen en az 10 karakterlik bir red gerekçesi giriniz!';
                }
            }
        }).then((result) => {
            if (result.isConfirmed) {
                const rejectNoteField = document.getElementById('rejectNote');
                if (rejectNoteField) rejectNoteField.value = result.value.trim();
                const formReject = document.getElementById('formReject');
                if (formReject) formReject.submit();
            }
        });
        return;
    }
    if (type === 'approve' && Array.isArray(window.__revizedFaaliyetNotes) && window.__revizedFaaliyetNotes.length > 0) {
        Swal.fire(
            'Onaylanamaz',
            'Revize işaretlenmiş faaliyet var! Başvuruyu onaylamadan önce ilgili faaliyetin durumunu değiştirin veya "Revizeyi Kullanıcıya Gönder" butonuna basın.',
            'warning'
        );
        return;
    }

    // 2. Onay veya Belge Bazlı Revize (Hem Birim Komisyonu hem ATDDİK için ortak)
    Swal.fire({
        title: 'Kararı Onaylıyor musunuz?',
        text: type === 'revise'
            ? "İşaretlenen belge notları sunucuya yazılacak ve kullanıcıya revize iletilecektir."
            : "Kararınız komisyon oylamasına dahil edilecektir.",
        icon: type === 'revise' ? 'warning' : 'question',
        showCancelButton: true,
        confirmButtonText: 'Evet',
        cancelButtonText: 'Vazgeç',
        confirmButtonColor: '#1e3c72',
        reverseButtons: true
    }).then((result) => {
        if (result.isConfirmed) {
            if (type === 'approve') document.getElementById('formApprove').submit();
            else if (type === 'revise') flushFileNotesThenSubmitRevise();
        }
    });
}

/** Hem ATDDİK hem Birim Komisyonu: belge notları "Notu Kaydet" ile DB'ye gitmez; Revize İste ile toplu kaydedilir. */
function flushFileNotesThenSubmitRevise() {
    if (
        window.isAtddik &&
        !window.isAtddikTakvimAcik &&
        !window.isItirazTakvimAcik
    ) {
        Swal.fire('Hata', 'ATDDİK değerlendirme takvimi dışındasınız.', 'error');
        return;
    }
    if (!window.isAtddik && !window.isBirimIncelemeAcik) {
        Swal.fire('Hata', 'Birim inceleme takvimi kapalıdır.', 'error');
        return;
    }

    const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value;
    const tasks = [];
    const summaryParts = [];
    let hasShortNote = false;

    document.querySelectorAll('#komisyonFilesList textarea[id^="fileNote_"]').forEach((ta) => {
        const m = /^fileNote_(\d+)$/.exec(ta.id);
        if (!m) return;
        const fileId = parseInt(m[1], 10);
        const note = ta.value.trim();
        if (note.length > 0 && note.length < 10) {
            hasShortNote = true;
            return;
        }
        if (note.length < 10) return;

        const fileTitle = ta.closest('.file-item')?.querySelector('span[title]')?.getAttribute('title') || `Belge #${fileId}`;
        summaryParts.push(`${fileTitle}: ${note}`);

        const fd = new FormData();
        fd.append('fileId', fileId);
        fd.append('note', note);
        tasks.push(
            fetch('/Index?handler=SaveFileNote', {
                method: 'POST',
                headers: { RequestVerificationToken: token },
                body: fd
            }).then((r) => r.json())
        );
    });

    if (hasShortNote) {
        Swal.fire('Eksik Bilgi', 'Girilen belge revize notları en az 10 karakter olmalıdır.', 'warning');
        return;
    }

    const revizedFaaliyetler = Array.isArray(window.__revizedFaaliyetNotes) ? window.__revizedFaaliyetNotes : [];

    if (tasks.length === 0 && revizedFaaliyetler.length === 0) {
        Swal.fire(
            'Eksik Bilgi',
            'Lütfen en az bir faaliyet için "İşlemler → Revize İste" üzerinden revize notu giriniz.',
            'warning'
        );
        return;
    }

    const tumNotlar = [...revizedFaaliyetler, ...summaryParts];

    Promise.all(tasks)
        .then((results) => {
            if (results.every((r) => r && r.success)) {
                document.getElementById('reviseNote').value = tumNotlar.join(' | ');
                document.getElementById('formRevise').submit();
            } else {
                Swal.fire('Hata', 'Bir veya daha fazla belge notu kaydedilemedi. Lütfen tekrar deneyiniz.', 'error');
            }
        })
        .catch(() => {
            Swal.fire('Hata', 'Sunucu bağlantısında sorun oluştu.', 'error');
        });
}
// DOSYA LİSTESİNE "REVİZE İSTE" BUTONU EKLEYEN FONKSİYON (Birim + ATDDİK Ortak)
function renderFiles(files, containerId, canDelete = false) {
    const container = document.getElementById(containerId);
    if (!container) return;
    container.innerHTML = "";

    if (!files || files.length === 0) {
        container.innerHTML = "<div class='text-muted small p-2'>Dosya yüklenmemiş.</div>";
        return;
    }

    files.forEach(f => {
        const isNew = f.dosyaAdi.startsWith("[GÜNCELLENDİ]");
        const cleanName = isNew ? f.dosyaAdi.replace("[GÜNCELLENDİ] ", "") : f.dosyaAdi;

        const item = document.createElement('div');
        item.className = 'file-item border px-4 py-3 mb-3 bg-white rounded shadow-sm';
        item.style.display = "block";

        let reviseButton = "";
        let reviseNoteArea = "";

        if (!window.isSecretariatReadOnly && containerId === 'komisyonFilesList' && !window.__fileReviseLocked) {
            reviseButton = `
                <button type="button" class="btn btn-soft-revise btn-sm" onclick="toggleFileReviseArea(${f.id})">
                    <i class="bi bi-pencil-square me-1"></i> Revize İste
                </button>`;

            reviseNoteArea = `
                <div id="reviseArea_${f.id}" class="d-none mt-3 p-3 rounded-3" style="background-color: #fffdf5; border: 1px solid #fde68a; width: 100%; clear: both;">
                    <div class="mb-2 d-flex align-items-center">
                        <i class="bi bi-exclamation-triangle me-2" style="color: #b45309;"></i>
                        <span class="fw-semibold small" style="color: #92400e;">Bu Belge İçin Revize Notu:</span>
                    </div>
                    <textarea class="form-control form-control-sm mb-2" id="fileNote_${f.id}" rows="3"
                              style="resize: none; width: 100%; border-color: #fde68a;"
                              placeholder="Kullanıcıya iletilecek eksiklik notunu yazın...">${escapeHtml(f.revizeNotu || '')}</textarea>
                    <div class="d-flex justify-content-end">
                        <button type="button" class="btn btn-soft-primary btn-sm px-4" onclick="saveFileNote(${f.id})">
                            <i class="bi bi-save me-2"></i> Notu Kaydet
                        </button>
                    </div>
                </div>`;
        }

        item.innerHTML = `
            <div style="display: flex; justify-content: space-between; align-items: center; width: 100%; gap: 8px;">
                <div style="display: flex; align-items: center; overflow: hidden; flex: 1; min-width: 0;">
                    <i class="bi bi-file-earmark-pdf fs-4 text-primary me-3 flex-shrink-0"></i>
                    <span class="text-truncate fw-medium text-dark" title="${escapeHtml(cleanName)}" style="font-size: 14px;">
                        ${isNew ? '<span class="badge bg-success me-1" style="font-size:10px;">GÜNCELLENDİ</span>' : ''} ${escapeHtml(cleanName)}
                    </span>
                </div>
                <div style="display: flex; gap: 8px; flex-shrink: 0; margin-left: auto;">
                   <a href="${safeHref(f.dosyaYolu)}" target="_blank" rel="noopener noreferrer" class="btn btn-soft-primary btn-sm px-3 d-flex align-items-center">

                        <i class="bi bi-eye me-2"></i> Görüntüle
                    </a>
                    ${reviseButton}
                    ${canDelete ? `<button type="button" class="btn btn-soft-reject btn-sm" onclick="deleteFile(${f.id}, this)"><i class="bi bi-trash"></i></button>` : ''}
                </div>
            </div>
            ${reviseNoteArea}
        `;

        container.appendChild(item);
    });
}

// Not alanını açan yardımcı fonksiyon
function toggleFileReviseArea(fileId) {
    if (window.__fileReviseLocked) {
        if (typeof Swal !== 'undefined') {
            Swal.fire('İşlem yapılamaz', 'Bu başvuru şu an belge revize işlemine kapalıdır.', 'info');
        }
        return;
    }
    if (window.isAtddik && !window.isAtddikTakvimAcik && !window.isItirazTakvimAcik) {
        if (typeof Swal !== 'undefined') {
            Swal.fire('İşlem yapılamaz', 'ATDDİK değerlendirme takvimi dışındasınız.', 'info');
        }
        return;
    }
    if (!window.isAtddik && !window.isBirimIncelemeAcik) {
        if (typeof Swal !== 'undefined') {
            Swal.fire('İşlem yapılamaz', 'Birim inceleme takvimi kapalıdır.', 'info');
        }
        return;
    }

    const area = document.getElementById('reviseArea_' + fileId);
    if (area) {
        area.classList.toggle('d-none');
        if (!area.classList.contains('d-none')) {
            document.getElementById('fileNote_' + fileId).focus();
        }
    }
}

function saveFileNote(fileId) {
    const noteEl = document.getElementById('fileNote_' + fileId);
    const note = noteEl ? noteEl.value.trim() : "";

    if (window.isAtddik === true) {
        if (!window.isAtddikTakvimAcik && !window.isItirazTakvimAcik) {
            Swal.fire('Hata', 'ATDDİK değerlendirme takvimi dışındasınız.', 'error');
            return;
        }
    } else if (!window.isBirimIncelemeAcik) {
        Swal.fire('Hata', 'Birim inceleme takvimi dışında not kaydedemezsiniz.', 'error');
        return;
    }

    if (note.length < 10) {
        Swal.fire({
            icon: 'warning',
            title: 'Eksik Bilgi',
            text: 'Revize notu en az 10 karakter olmalıdır.',
            confirmButtonColor: '#f8bb86',
            confirmButtonText: 'Tamam'
        });
        return;
    }

    const area = document.getElementById('reviseArea_' + fileId);
    if (area) {
        area.classList.add('d-none');
        area.style.border = '';
    }
    const Toast = Swal.mixin({
        toast: true,
        position: 'top-end',
        showConfirmButton: false,
        timer: 2200,
        timerProgressBar: true
    });
    Toast.fire({
        icon: 'info',
        title: 'Not taslakta; göndermek için Revize İste'
    });
}

function changeTakvimDonem(id) {
    window.location.href = window.location.pathname + "?SelectedTakvimDonemId=" + id;
}
// Sayfalama değişkenleri
let currentPage = {
    'incomingAppsTable': 1,
    'commissionDecisionsTable': 1,
    'userAppsTable': 1 
};
const pageSize = 10;

function setupPagination(tableId, paginationContainerId) {
    const table = document.getElementById(tableId);
    const container = document.getElementById(paginationContainerId);
    if (!table || !container) return;

    // ÖNEMLİ: Sadece kullanıcı filtresine takılmayan satırları baz al
    const allRows = Array.from(table.querySelectorAll('tbody tr'));
    const visibleRows = allRows.filter(row => row.getAttribute('data-filtered-out') !== 'true');

    const pageCount = Math.ceil(visibleRows.length / pageSize);
    container.innerHTML = '';

    // Eğer veri yoksa veya tek sayfaysa butonları gösterme ama satırları yönet
    if (pageCount <= 1) {
        showPage(tableId, 1, visibleRows);
        return;
    }

    // Geri Butonu
    const prevBtn = document.createElement('button');
    prevBtn.innerHTML = '<i class="bi bi-chevron-left"></i>';
    prevBtn.disabled = currentPage[tableId] === 1;
    prevBtn.onclick = (e) => {
        e.preventDefault();
        currentPage[tableId]--;
        setupPagination(tableId, paginationContainerId);
    };
    container.appendChild(prevBtn);

    // Sayfa Numaraları
    for (let i = 1; i <= pageCount; i++) {
        const btn = document.createElement('button');
        btn.innerText = i;
        if (i === currentPage[tableId]) btn.classList.add('active');
        btn.onclick = (e) => {
            e.preventDefault();
            currentPage[tableId] = i;
            setupPagination(tableId, paginationContainerId);
        };
        container.appendChild(btn);
    }

    // İleri Butonu
    const nextBtn = document.createElement('button');
    nextBtn.innerHTML = '<i class="bi bi-chevron-right"></i>';
    nextBtn.disabled = currentPage[tableId] === pageCount;
    nextBtn.onclick = (e) => {
        e.preventDefault();
        currentPage[tableId]++;
        setupPagination(tableId, paginationContainerId);
    };
    container.appendChild(nextBtn);

    showPage(tableId, currentPage[tableId], visibleRows);
}

function showPage(tableId, page, activeRows) {
    const table = document.getElementById(tableId);
    const allRows = Array.from(table.querySelectorAll('tbody tr'));

    // Önce istisnasız tüm satırları gizle
    allRows.forEach(r => r.style.display = 'none');

    // Sadece mevcut sayfaya düşen ve filtrelenmemiş satırları göster
    const start = (page - 1) * pageSize;
    const end = start + pageSize;

    activeRows.slice(start, end).forEach(r => {
        r.style.display = '';
    });
}
/**
 * Sekreterya Duyuru Silme Onayı
 * @param {HTMLButtonElement} btn - Tıklanan buton
 */
function confirmDeleteDuyuru(btn) {
    const form = btn.closest('form');

    Swal.fire({
        title: 'Emin misiniz?',
        text: "Bu duyuru kaydı kalıcı olarak silinecektir!",
        icon: 'warning',
        showCancelButton: true,
        confirmButtonColor: '#d33',
        cancelButtonColor: '#3085d6',
        confirmButtonText: 'Evet',
        cancelButtonText: 'Hayır',
        reverseButtons: true 
    }).then((result) => {
        if (result.isConfirmed) {
            form.submit(); 
        }
    });
}

function initializeSearchableSelects() {
    document.querySelectorAll('.searchable-select').forEach((el) => {
        if (el.tomselect) return;

        new TomSelect(el, {
            create: false,
            maxOptions: null,
            placeholder: "Seçiniz...", 
            allowEmptyOption: true,
            onInitialize: function () {
                if (this.getValue() === "") {
                    this.clear(true);
                }
            },
            render: {
                option: function (data, escape) {
                    if (data.value === '') {
                        return '<div style="display:none"></div>'; 
                    }
                    return '<div>' + escape(data.text) + '</div>';
                }
            },
            sortField: {
                field: "text",
                direction: "asc"
            }
        });
    });
}

function replaceFileStep(fileId, btnElement) {
    Swal.fire({
        title: 'Dosyayı Değiştir',
        text: "Eski belge sistemden kaldırılacaktır. Hemen ardından aşağıdaki 'Yeni Kanıt Ekle' alanından güncel dosyayı yüklemeniz gerekmektedir. Onaylıyor musunuz?",
        icon: 'warning',
        showCancelButton: true,
        confirmButtonColor: '#ffc107',
        cancelButtonColor: '#6c757d',
        confirmButtonText: 'Evet, Değiştir',
        cancelButtonText: 'Vazgeç'
    }).then((result) => {
        if (result.isConfirmed) {
            const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value;
            const formData = new FormData();
            formData.append('dosyaId', fileId);
            if (token) formData.append('__RequestVerificationToken', token);

            fetch('/Index?handler=DeleteFile', { method: 'POST', body: formData })
                .then(r => r.json())
                .then(res => {
                    if (res.success) {
                        btnElement.closest('.file-item').remove();
                        Swal.fire({
                            icon: 'info',
                            title: 'Eski Dosya Kaldırıldı',
                            text: 'Lütfen şimdi aşağıdaki "Yeni Kanıt/Belge Ekle" kısmından güncel dosyayı seçiniz.',
                            timer: 3000,
                            showConfirmButton: true
                        });
                        document.querySelector('input[name="yeniDosyalar"]').scrollIntoView({ behavior: 'smooth' });
                    }
                });
        }
    });
}

function startImpersonation() {
    const userId = document.getElementById('superUserImpersonateSelect').value;
    if (!userId) {
        Swal.fire('Hata', 'Lütfen bir kullanıcı seçin.', 'error');
        return;
    }

    Swal.fire({
        title: 'Emin misiniz?',
        text: 'Bu işlem sizi seçilen kullanıcının hesabına aktaracaktır.',
        icon: 'warning',
        showCancelButton: true,
        confirmButtonText: 'Evet, Başlat',
        cancelButtonText: 'İptal',
        confirmButtonColor: '#ffc107'
    }).then((result) => {
        if (result.isConfirmed) {
            const form = document.createElement('form');
            form.method = 'POST';
            form.action = '?handler=Impersonate';

            const input = document.createElement('input');
            input.type = 'hidden';
            input.name = 'targetUserId';
            input.value = userId;

            const token = document.querySelector('input[name="__RequestVerificationToken"]').value;
            const tokenInput = document.createElement('input');
            tokenInput.type = 'hidden';
            tokenInput.name = '__RequestVerificationToken';
            tokenInput.value = token;

            form.appendChild(input);
            form.appendChild(tokenInput);
            document.body.appendChild(form);
            form.submit();
        }
    });
}

function viewLogTrace(btn) {
    const trace = btn.getAttribute('data-trace');

    if (!trace || trace === "null") {
        Swal.fire('Bilgi', 'Bu hata için teknik detay (StackTrace) bulunamadı.', 'info');
        return;
    }

    Swal.fire({
        title: 'Hata Teknik Detayı',
        html: `<div style="text-align:left; font-family:monospace; font-size:11px; background:#f8f9fa; padding:15px; border:1px solid #dee2e6; border-radius:5px; max-height:450px; overflow-y:auto; white-space:pre-wrap; word-break:break-all;">${escapeHtml(trace)}</div>`,
        icon: 'error',
        width: '80%',
        confirmButtonText: 'Anladım',
        confirmButtonColor: '#d33'
    });
}
window.handleNotificationItemClick = async function (id, view, basvuruId) {
    const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value;
    const fd = new FormData();
    fd.append('id', id);
    if (token) fd.append('__RequestVerificationToken', token);

    // Bildirimi okundu işaretle
    fetch('?handler=MarkNotificationRead', { method: 'POST', body: fd });

    const dropdown = document.getElementById('notificationDropdown');
    if (dropdown) dropdown.classList.add('d-none');

    if (basvuruId) {
        const isActuallyManager = window.isSuperUser || window.isSekreteryaRole ||
            window.isAtddik || window.isKomisyon ||
            (document.getElementById('link-system-dev') !== null);

        const targetView = isActuallyManager ? 'incoming-apps' : view;

        showView(targetView);

        setTimeout(() => {
            if (isActuallyManager) {
                // EĞER YÖNETİCİ İSE: Başvuru Değerlendirme Paneli (openReviewModal)
                if (typeof openReviewModal === 'function') {
                    openReviewModal(basvuruId, { incomingStatusId: 0, externalLock: null });
                }
            } else {
                // EĞER STANDART KULLANICI İSE: Başvuru Detaylarım (openUserModal)
                if (typeof openUserModal === 'function') {
                    openUserModal(basvuruId);
                }
            }
        }, 400); 
    } else {
        showView(view);
    }
};

function filterSuperUserTable(tableId, searchInputId, selectFilterId, quickTimeId, startDateId, endDateId, countBadgeId) {
    const table = document.getElementById(tableId);
    if (!table) return;

    const searchText = (document.getElementById(searchInputId)?.value || '').toLowerCase().trim();
    const selectedIslem = selectFilterId ? (document.getElementById(selectFilterId)?.value || '') : '';
    const quickTime = quickTimeId ? (document.getElementById(quickTimeId)?.value || '') : '';
    const startVal = startDateId ? (document.getElementById(startDateId)?.value || '') : '';
    const endVal = endDateId ? (document.getElementById(endDateId)?.value || '') : '';

    const now = new Date();
    let minDate = null;
    let maxDate = null;

    if (quickTime === '1h') {
        minDate = new Date(now.getTime() - 60 * 60 * 1000);
    } else if (quickTime === 'today') {
        minDate = new Date(now.getFullYear(), now.getMonth(), now.getDate(), 0, 0, 0);
    } else if (quickTime === '7d') {
        minDate = new Date(now.getTime() - 7 * 24 * 60 * 60 * 1000);
    } else if (quickTime === '30d') {
        minDate = new Date(now.getTime() - 30 * 24 * 60 * 60 * 1000);
    } else {
        if (startVal) minDate = new Date(startVal + 'T00:00:00');
        if (endVal) maxDate = new Date(endVal + 'T23:59:59');
    }

    const rows = table.querySelectorAll('tbody tr');
    let totalCount = 0;
    let visibleCount = 0;

    rows.forEach(row => {
        if (row.querySelector('td[colspan]')) return;
        totalCount++;

        const rowText = (row.textContent || '').toLowerCase();
        const rowIslem = row.getAttribute('data-islem') || '';
        const tsStr = row.getAttribute('data-timestamp') || '';

        const matchesText = !searchText || rowText.includes(searchText);
        const matchesIslem = !selectedIslem || rowIslem === selectedIslem;

        let matchesTime = true;
        if ((minDate || maxDate) && tsStr) {
            const rowDate = new Date(tsStr);
            if (!isNaN(rowDate.getTime())) {
                if (minDate && rowDate < minDate) matchesTime = false;
                if (maxDate && rowDate > maxDate) matchesTime = false;
            }
        }

        const visible = matchesText && matchesIslem && matchesTime;
        row.style.display = visible ? '' : 'none';
        if (visible) visibleCount++;
    });

    if (countBadgeId) {
        const badge = document.getElementById(countBadgeId);
        if (badge) {
            badge.textContent = totalCount > 0 ? `${visibleCount} / ${totalCount} kayıt` : '';
        }
    }
}

function onQuickRangeChange(tableId, searchInputId, selectFilterId, quickTimeId, startDateId, endDateId, countBadgeId) {
    const startEl = document.getElementById(startDateId);
    const endEl = document.getElementById(endDateId);
    if (startEl) startEl.value = '';
    if (endEl) endEl.value = '';
    filterSuperUserTable(tableId, searchInputId, selectFilterId, quickTimeId, startDateId, endDateId, countBadgeId);
}

function onManualDateChange(tableId, searchInputId, selectFilterId, quickTimeId, startDateId, endDateId, countBadgeId) {
    const quickEl = document.getElementById(quickTimeId);
    if (quickEl) quickEl.value = '';
    filterSuperUserTable(tableId, searchInputId, selectFilterId, quickTimeId, startDateId, endDateId, countBadgeId);
}

function resetSuperUserFilters(tableId, searchInputId, selectFilterId, quickTimeId, startDateId, endDateId, countBadgeId) {
    if (searchInputId && document.getElementById(searchInputId)) document.getElementById(searchInputId).value = '';
    if (selectFilterId && document.getElementById(selectFilterId)) document.getElementById(selectFilterId).value = '';
    if (quickTimeId && document.getElementById(quickTimeId)) document.getElementById(quickTimeId).value = '';
    if (startDateId && document.getElementById(startDateId)) document.getElementById(startDateId).value = '';
    if (endDateId && document.getElementById(endDateId)) document.getElementById(endDateId).value = '';
    filterSuperUserTable(tableId, searchInputId, selectFilterId, quickTimeId, startDateId, endDateId, countBadgeId);
}
function escSiteHtml(str) {
    if (!str) return '';
    return String(str)
        .replace(/&/g, '&amp;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;')
        .replace(/"/g, '&quot;');
}

function getFaaliyetBadge(durum, taslakMi = false) {
    if (durum === 'Onaylandı') return '<span class="badge bg-success">Onaylandı</span>';
    if (durum === 'Revize') {
        return taslakMi
            ? '<span class="badge bg-warning text-dark">Revize (Gönderilmedi)</span>'
            : '<span class="badge bg-warning text-dark">Revize İstendi</span>';
    }
    if (durum === 'Reddedildi') return '<span class="badge bg-danger">Reddedildi</span>';
    return '<span class="badge bg-secondary">Beklemede</span>';
}
function parseRevizeMesajlari(rawText, gonderenTipi) {
    if (!rawText) return [];
    return rawText
        .split(/\r?\n/)
        .map(s => s.trim())
        .filter(Boolean)
        .map((satir, idx) => {
            const mTaslak = /^\[TASLAK\]\s*(?:\(([^)]+)\):?\s*)?(.*)$/.exec(satir);
            if (mTaslak) {
                return {
                    tip: gonderenTipi,
                    taslak: true,
                    tarih: 'Taslak (Gönderilmedi)',
                    kim: mTaslak[1] || 'Başvuran',
                    mesaj: (mTaslak[2] || '').replace(/\\n/g, '\n'),
                    ts: Number.MAX_SAFE_INTEGER,
                    idx
                };
            }
            const m = /^\[(\d{2})\.(\d{2})\.(\d{4})\s+(\d{2}):(\d{2})(?::(\d{2}))?\]\s*(?:\(([^)]+)\):?\s*)?(.*)$/.exec(satir);
            if (m) {
                const [, gun, ay, yil, saat, dk, sn = '00', kim, icerik] = m;
                const ts = new Date(Number(yil), Number(ay) - 1, Number(gun), Number(saat), Number(dk), Number(sn)).getTime();
                return {
                    tip: gonderenTipi,
                    taslak: false,
                    tarih: `${gun}.${ay}.${yil} ${saat}:${dk}`,
                    kim: kim || (gonderenTipi === 'komisyon' ? 'Komisyon' : 'Başvuran'),
                    mesaj: (icerik || satir).replace(/\\n/g, '\n'),
                    ts,
                    idx
                };
            }
            const mOld = /^\(([^)]+)\)\s*:?\s*(.*)$/.exec(satir);
            return {
                tip: gonderenTipi,
                taslak: false,
                tarih: '',
                kim: mOld ? mOld[1] : (gonderenTipi === 'komisyon' ? 'Komisyon' : 'Başvuran'),
                mesaj: (mOld ? mOld[2] : satir).replace(/\\n/g, '\n'),
                ts: gonderenTipi === 'komisyon' ? idx : 1000 + idx,
                idx
            };
        });
}

function renderRevizeSohbetHtml(f) {
    const mesajlar = [
        ...parseRevizeMesajlari(f.revizeNotu, 'komisyon'),
        ...parseRevizeMesajlari(f.revizeCevabi, 'basvuran')
    ];
    if (mesajlar.length === 0) return '';

    mesajlar.sort((a, b) => {
        if (a.ts !== b.ts) return a.ts - b.ts;
        if (a.tip !== b.tip) return a.tip === 'komisyon' ? -1 : 1;
        return a.idx - b.idx;
    });

    const satirlar = mesajlar.map(m => {
        const isKomisyon = m.tip === 'komisyon';
        const rozet = isKomisyon
            ? '<span class="badge bg-warning">Komisyon</span>'
            : (m.taslak
                ? '<span class="badge bg-primary">Başvuran</span> <span class="badge bg-secondary">Taslak - Gönderilmedi</span>'
                : '<span class="badge bg-primary">Başvuran</span>');
        const bg = isKomisyon ? '#fffdf5' : (m.taslak ? '#f8fafc' : '#f4f8ff');
        const border = isKomisyon ? '3px solid #f59e0b' : (m.taslak ? '3px dashed #94a3b8' : '3px solid #3b82f6');
        return `
            <div class="p-2 rounded-3 mb-2" style="background:${bg}; border:1px solid #e5eaf2; border-left:${border};">
                <div class="d-flex align-items-center flex-wrap gap-2 mb-1" style="font-size:11.5px;">
                    ${rozet}
                    <strong>${escSiteHtml(m.kim)}</strong>
                    ${m.tarih ? `<span class="text-muted ms-auto">${escSiteHtml(m.tarih)}</span>` : ''}
                </div>
                <div class="small" style="white-space: pre-line; color:#334155;">${escSiteHtml(m.mesaj)}</div>
            </div>`;
    }).join('');

    return `
        <div class="mt-2">
            <div class="small fw-semibold text-muted mb-1"><i class="bi bi-chat-dots me-1"></i> Revize Yazışma Geçmişi</div>
            ${satirlar}
        </div>`;
}
function renderKomisyonFaaliyetVeDosyalar(data) {
    const container = document.getElementById('komisyonFilesList');
    if (!container) return;

    const faaliyetler = Array.isArray(data.faaliyetler) ? data.faaliyetler : [];
    const tumDosyalar = Array.isArray(data.dosyalar) ? data.dosyalar : [];
    window.__revizedFaaliyetNotes = faaliyetler
        .filter(f => f.durum === 'Revize')
        .map(f => `${f.faaliyetAdi || 'Faaliyet'}: ${f.revizeNotu || 'Revize istendi'}`);

    // Eski başvurular (faaliyetsiz) için mevcut akış çalışsın
    if (faaliyetler.length === 0) {
        renderFiles(tumDosyalar, 'komisyonFilesList', false);
        return;
    }

    container.innerHTML = '';

    const revizeBtn = document.querySelector('#formRevise button');
    if (revizeBtn) {
        revizeBtn.innerHTML = window.__revizedFaaliyetNotes.length > 0
            ? `<i class="bi bi-send me-1"></i> Revizeyi Kullanıcıya Gönder (${window.__revizedFaaliyetNotes.length})`
            : 'Revize İste';
    }

    if (window.__revizedFaaliyetNotes.length > 0 && !window.__fileReviseLocked) {
        const uyari = document.createElement('div');
        uyari.className = 'alert alert-warning py-2 px-3 small d-flex align-items-center gap-2 mb-3';
        uyari.innerHTML = `
            <i class="bi bi-exclamation-triangle-fill fs-5"></i>
            <div>
                <strong>Henüz Kullanıcıya Gönderilmedi:</strong> ${window.__revizedFaaliyetNotes.length} faaliyet için revize notu kaydedildi.
                İncelemeniz bitince sağ alttaki <strong>"Revizeyi Kullanıcıya Gönder"</strong> butonuna basmalısınız.
            </div>`;
        container.appendChild(uyari);
    }

    const baslik = document.createElement('div');
    baslik.className = 'fw-bold text-primary small mb-2';
    baslik.innerHTML = '<i class="bi bi-list-check me-1"></i> Beyan Edilen Faaliyetler (Kalem Bazlı İnceleme)';
    container.appendChild(baslik);

    faaliyetler.forEach((f, idx) => {
        const card = document.createElement('div');
        card.id = 'komisyonFaaliyetCard_' + f.id;
        card.className = 'border rounded p-3 mb-2 bg-white shadow-sm';

        const puanGosterim = f.onayPuan !== null && f.onayPuan !== undefined
            ? `Beyan: ${Number(f.beyanPuan).toFixed(2)} | <span class="text-success">Onay: ${Number(f.onayPuan).toFixed(2)}</span>`
            : `Puan: ${Number(f.beyanPuan).toFixed(2)}`;

        const islemlerMenu = window.__fileReviseLocked
            ? ''
            : `
                <div class="dropdown">
                    <button class="btn btn-sm btn-outline-secondary dropdown-toggle" type="button" data-bs-toggle="dropdown">
                        İşlemler
                    </button>
                    <ul class="dropdown-menu dropdown-menu-end shadow-sm border-0 rounded-3">
                        ${f.dosyaYolu ? `<li><a class="dropdown-item" href="${escapeHtml(f.dosyaYolu)}" target="_blank"><i class="bi bi-eye me-2" style="color:#1d4ed8;"></i> Kanıt Dosyasını Gör</a></li>` : ''}
                        <li><a class="dropdown-item" style="color:#047857;" href="javascript:void(0)" onclick="evaluateFaaliyet(${f.id}, 'Onayla', false)"><i class="bi bi-check-circle me-2"></i> Onayla</a></li>
                        <li><a class="dropdown-item" style="color:#1a365d;" href="javascript:void(0)" onclick="evaluateFaaliyet(${f.id}, 'Onayla', true, ${Number(f.onayPuan ?? f.beyanPuan)})"><i class="bi bi-pencil-square me-2"></i> Puan Düzenle &amp; Onayla</a></li>
                        <li><a class="dropdown-item" style="color:#b45309;" href="javascript:void(0)" onclick="evaluateFaaliyet(${f.id}, 'Revize', false)"><i class="bi bi-arrow-repeat me-2"></i> Revize İste (Not Yaz)</a></li>
                        <li><hr class="dropdown-divider"></li>
                        <li><a class="dropdown-item" style="color:#b91c1c;" href="javascript:void(0)" onclick="evaluateFaaliyet(${f.id}, 'Reddet', false)"><i class="bi bi-x-circle me-2"></i> Reddet</a></li>
                    </ul>
                </div>`;

        card.innerHTML = `
            <div class="d-flex justify-content-between align-items-start gap-3">
                <div style="flex: 1; min-width: 0;">
                    <div class="d-flex align-items-center flex-wrap gap-2 mb-1">
                        <span class="badge bg-light text-dark border">${escSiteHtml(f.maddeKodu || f.kategoriKodu)}</span>
                        <span class="fw-bold small">${idx + 1}. ${puanGosterim}</span>
                        <span class="small text-muted">| Sayı/Sıra: / ${f.kisiSayisi} / ${f.yazarSirasi} | Yıl: ${f.yil || '-'}</span>
                    </div>
                    <div class="fw-semibold" style="font-size: 13.5px;">${escSiteHtml(f.faaliyetAdi)}</div>
                    ${f.detay ? `<div class="small text-muted mt-1">${escSiteHtml(f.detay)}</div>` : ''}
                    ${f.dosyaAdi ? `<div class="small mt-1"><i class="bi bi-paperclip text-primary"></i> <a href="${safeHref(f.dosyaYolu)}" target="_blank" rel="noopener noreferrer">${escSiteHtml(f.dosyaAdi)}</a></div>` : ''}
                    ${renderRevizeSohbetHtml(f)}
                </div>
                <div class="d-flex flex-column align-items-end gap-1 flex-shrink-0">
                    <div id="faaliyetBadge_${f.id}">${getFaaliyetBadge(f.durum, !window.__fileReviseLocked)}</div>
                    ${islemlerMenu}
                </div>
            </div>
        `;
        container.appendChild(card);
    });

    // Genel dosyalar (Aydınlatma, Beyan Formu, Ek Belgeler)
    const genelDosyalar = tumDosyalar.filter(d => !d.basvuruFaaliyetId);
    if (genelDosyalar.length > 0) {
        const gBaslik = document.createElement('div');
        gBaslik.className = 'fw-bold text-secondary small mt-3 mb-2';
        gBaslik.innerHTML = '<i class="bi bi-folder2-open me-1"></i> Resmi Belgeler ve Genel Dosyalar';
        container.appendChild(gBaslik);

        const genelDiv = document.createElement('div');
        genelDiv.id = 'komisyonGenelDosyalarSub';
        container.appendChild(genelDiv);
        renderFiles(genelDosyalar, 'komisyonGenelDosyalarSub', false);
    }
}

async function evaluateFaaliyet(faaliyetId, karar, puanSor, mevcutPuan) {
    let onayPuan = null;
    let revizeNotu = null;

    if (karar === 'Onayla' && puanSor) {
        const { value: girilen } = await Swal.fire({
            title: 'Puan Düzenle ve Onayla',
            input: 'number',
            inputAttributes: { step: '0.01', min: '0' },
            inputValue: mevcutPuan ?? 0,
            showCancelButton: true,
            confirmButtonText: 'Kaydet ve Onayla',
            cancelButtonText: 'Vazgeç'
        });
        if (girilen === undefined) return;
        onayPuan = girilen;
    }

    if (karar === 'Revize') {
        const { value: not } = await Swal.fire({
            title: 'Revize Notu Yaz',
            input: 'textarea',
            inputPlaceholder: 'Örn: Derginin indeks kanıtı veya ilk iki sayfası eksiktir...',
            showCancelButton: true,
            confirmButtonText: 'Revize İste',
            cancelButtonText: 'Vazgeç',
            inputValidator: (val) => (!val || val.trim().length < 5) ? 'En az 5 karakter yazınız.' : null
        });
        if (!not) return;
        revizeNotu = not;
    }

    if (karar === 'Reddet') {
        const { value: not, isConfirmed } = await Swal.fire({
            title: 'Faaliyeti Reddet',
            input: 'textarea',
            inputPlaceholder: 'Red gerekçesi (isteğe bağlı)...',
            showCancelButton: true,
            confirmButtonColor: '#dc3545',
            confirmButtonText: 'Reddet',
            cancelButtonText: 'Vazgeç'
        });
        if (!isConfirmed) return;
        revizeNotu = not || '';
    }

    const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value || '';
    const fd = new FormData();
    fd.append('faaliyetId', faaliyetId);
    fd.append('karar', karar);
    if (onayPuan !== null) fd.append('onayPuan', onayPuan);
    if (revizeNotu !== null) fd.append('revizeNotu', revizeNotu);
    if (token) fd.append('__RequestVerificationToken', token);

    const res = await fetch('/Index?handler=EvaluateFaaliyet', { method: 'POST', body: fd });
    const result = await res.json();

    if (!result.success) {
        Swal.fire('Hata', result.message || 'İşlem başarısız.', 'error');
        return;
    }

    if (result.yeniToplamOnayPuan) {
        const mdlScore = document.getElementById('mdlScore');
        if (mdlScore) mdlScore.textContent = result.yeniToplamOnayPuan;
        const mdlOnayInput = document.getElementById('mdlOnaylananPuan');
        if (mdlOnayInput) mdlOnayInput.value = result.yeniToplamOnayPuan;
    }

    const basvuruId = document.getElementById('reviseId')?.value;
    if (basvuruId) {
        const detailRes = await fetch('/Index?handler=ApplicationDetails&id=' + basvuruId);
        const detailData = await detailRes.json();
        renderKomisyonFaaliyetVeDosyalar(detailData);
    }

    Swal.fire({ icon: 'success', title: 'Kaydedildi', text: `Faaliyet durumu: ${result.durum}`, timer: 1400, showConfirmButton: false });
}

function renderUserFaaliyetVeDosyalar(data, isItemBasedRevision) {
    const container = document.getElementById('userFilesList');
    if (!container) return;

    const faaliyetler = Array.isArray(data.faaliyetler) ? data.faaliyetler : [];
    const tumDosyalar = Array.isArray(data.dosyalar) ? data.dosyalar : [];

    if (faaliyetler.length === 0) {
        renderUserFilesWithNotes(tumDosyalar, 'userFilesList', false, isItemBasedRevision);
        return;
    }

    container.innerHTML = '';
    if (data.durumId === 5 && faaliyetler.some(f => f.durum === 'Revize' && f.revizeCevabi)) {
        const bilgi = document.createElement('div');
        bilgi.className = 'alert alert-info py-2 px-3 small d-flex justify-content-between align-items-center gap-2 mb-3';
        bilgi.innerHTML = `
            <div>
                <i class="bi bi-info-circle-fill me-1"></i>
                <strong>Taslak Kaydedildi:</strong> Cevabınızın komisyona iletilmesi için <strong>"Düzenle ve Yeniden Gönder"</strong> sekmesinden <strong>"Değişiklikleri Gönder"</strong> butonuna basmalısınız.
            </div>
            <button type="button" class="btn btn-sm btn-primary flex-shrink-0" onclick="document.getElementById('edit-tab')?.click()">
                Sekmeye Git
            </button>`;
        container.appendChild(bilgi);
    }

    faaliyetler.forEach((f, idx) => {
        const card = document.createElement('div');
        card.className = `border rounded p-3 mb-2 bg-white shadow-sm ${f.durum === 'Revize' ? 'border-warning' : ''}`;

        const gruplar = Array.isArray(f.revizeGruplari) && f.revizeGruplari.length > 0 ? f.revizeGruplari : null;
        let sohbetVeButonHtml = '';

        if (gruplar) {
            sohbetVeButonHtml = gruplar.map(g => {
                const grupSohbet = renderRevizeSohbetHtml({ revizeNotu: g.revizeNotu, revizeCevabi: g.revizeCevabi });
                const btn = (data.durumId === 5 && f.durum === 'Revize')
                    ? `<button type="button" class="btn btn-sm btn-outline-primary mt-2" onclick="writeRevizeCevabi(${f.id}, ${g.hedefKullaniciId})">
                           <i class="bi bi-reply me-1"></i> Revize Cevabı Yaz (${escSiteHtml(g.hedefAdSoyad)})
                       </button>`
                    : '';
                return `<div class="mt-2">${grupSohbet}${btn}</div>`;
            }).join('');
        } else {
            const btn = (data.durumId === 5 && f.durum === 'Revize')
                ? `<button type="button" class="btn btn-sm btn-outline-primary mt-2" onclick="writeRevizeCevabi(${f.id})">
                       <i class="bi bi-reply me-1"></i> Revize Cevabı Yaz
                   </button>`
                : '';
            sohbetVeButonHtml = `${renderRevizeSohbetHtml(f)}${btn}`;
        }

        card.innerHTML = `
            <div class="d-flex justify-content-between align-items-start gap-2">
                <div style="flex:1;">
                    <div class="fw-bold small">${idx + 1}. Puan: ${Number(f.onayPuan ?? f.beyanPuan).toFixed(2)}
                        <span class="text-muted fw-normal">| Sayı/Sıra: / ${f.kisiSayisi} / ${f.yazarSirasi} | Yıl: ${f.yil || '-'}</span>
                    </div>
                    <div class="fw-semibold mt-1" style="font-size:13.5px;">${escSiteHtml(f.faaliyetAdi)}</div>
                    ${f.dosyaYolu ? `<div class="small mt-1"><a href="${safeHref(f.dosyaYolu)}" target="_blank" rel="noopener noreferrer"><i class="bi bi-file-earmark-pdf text-danger me-1"></i>${escSiteHtml(f.dosyaAdi)}</a></div>` : ''}
                    ${sohbetVeButonHtml}
                </div>
                <div>${getFaaliyetBadge(f.durum)}</div>
            </div>
        `;
        container.appendChild(card);
    });

    const genelDosyalar = tumDosyalar.filter(d => !d.basvuruFaaliyetId);
    if (genelDosyalar.length > 0) {
        const sub = document.createElement('div');
        sub.id = 'userGenelDosyalarSub';
        sub.className = 'mt-3';
        container.appendChild(sub);
        renderUserFilesWithNotes(genelDosyalar, 'userGenelDosyalarSub', false, isItemBasedRevision);
    }
}

async function writeRevizeCevabi(faaliyetId, hedefKullaniciId = null) {
    const { value: cevap } = await Swal.fire({
        title: 'Revize Cevabı Yaz',
        input: 'textarea',
        inputPlaceholder: 'Örn: İlgili makalenin istenen sayfaları görünecek şekilde güncellenmiştir.',
        showCancelButton: true,
        confirmButtonText: 'Taslağa Kaydet',
        cancelButtonText: 'İptal',
        inputValidator: (v) => (!v || v.trim().length < 5) ? 'En az 5 karakter yazınız.' : null
    });
    if (!cevap) return;

    const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value || '';
    const fd = new FormData();
    fd.append('faaliyetId', faaliyetId);
    fd.append('revizeCevabi', cevap);
    if (hedefKullaniciId) fd.append('hedefKullaniciId', hedefKullaniciId);
    if (token) fd.append('__RequestVerificationToken', token);

    const res = await fetch('/Index?handler=SaveFaaliyetRevizeCevabi', { method: 'POST', body: fd });
    const result = await res.json();
    if (!result.success) {
        Swal.fire('Hata', result.message || 'Taslağa kaydedilemedi.', 'error');
        return;
    }

    if (window.__currentUserBasvuruId) {
        const detailRes = await fetch('/Index?handler=ApplicationDetails&id=' + window.__currentUserBasvuruId);
        const detailData = await detailRes.json();
        renderUserFaaliyetVeDosyalar(detailData, true);
    }

    Swal.fire({
        icon: 'info',
        title: 'Taslağa Kaydedildi',
        html: 'Cevabınız taslağa kaydedildi.<br><small class="text-muted">Komisyona göndermek için <b>"Düzenle ve Yeniden Gönder"</b> sekmesinden <b>"Değişiklikleri Gönder"</b> butonuna basmalısınız.</small>',
        confirmButtonText: 'Tamam'
    });
}
function getAntiForgeryToken(containerSelector) {
    const scope = containerSelector ? document.querySelector(containerSelector) : document;
    const tokenInput = (scope && scope.querySelector('input[name="__RequestVerificationToken"]'))
        || document.querySelector('input[name="__RequestVerificationToken"]');
    return tokenInput ? tokenInput.value : '';
}

function showPwdModalAlert(elementId, type, message) {
    const el = document.getElementById(elementId);
    if (!el) return;
    el.className = `alert alert-${type} small mb-3`;
    el.textContent = message;
}

function hidePwdModalAlert(elementId) {
    const el = document.getElementById(elementId);
    if (!el) return;
    el.className = 'alert d-none small mb-3';
    el.textContent = '';
}

function resetOwnPasswordModal() {
    hidePwdModalAlert('ownPwdAlert');
    const step1 = document.getElementById('ownPwdStep1');
    const step2 = document.getElementById('ownPwdStep2');
    if (step1) step1.style.display = 'block';
    if (step2) step2.style.display = 'none';
    const otpEl = document.getElementById('ownPwdOtpCode');
    const newEl = document.getElementById('ownPwdNew');
    const confirmEl = document.getElementById('ownPwdConfirm');
    if (otpEl) otpEl.value = '';
    if (newEl) newEl.value = '';
    if (confirmEl) confirmEl.value = '';
}

document.addEventListener('DOMContentLoaded', () => {
    const ownModal = document.getElementById('changeOwnPasswordModal');
    if (ownModal) {
        ownModal.addEventListener('show.bs.modal', () => {
            const curEl = document.getElementById('ownPwdCurrent');
            if (curEl) curEl.value = '';
            resetOwnPasswordModal();
        });
    }
});

async function sendOwnPasswordCode() {
    hidePwdModalAlert('ownPwdAlert');
    const currentPwd = document.getElementById('ownPwdCurrent')?.value || '';
    const btn = document.getElementById('ownPwdSendCodeBtn');
    if (!currentPwd.trim()) {
        showPwdModalAlert('ownPwdAlert', 'danger', 'Lütfen mevcut şifrenizi girin.');
        return;
    }

    if (btn) btn.disabled = true;
    try {
        const body = new URLSearchParams();
        body.append('mevcutSifre', currentPwd);
        const resp = await fetch('?handler=SendOwnPasswordCode', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/x-www-form-urlencoded; charset=UTF-8',
                'RequestVerificationToken': getAntiForgeryToken('#view-profile')
            },
            body: body.toString()
        });
        const data = await resp.json();
        if (!data.ok) {
            showPwdModalAlert('ownPwdAlert', 'danger', data.message || 'Doğrulama kodu gönderilemedi.');
            return;
        }

        const step1 = document.getElementById('ownPwdStep1');
        const step2 = document.getElementById('ownPwdStep2');
        const infoEl = document.getElementById('ownPwdSentEmailInfo');
        if (infoEl) infoEl.textContent = data.message || `${data.maskedEmail} adresine kod gönderildi.`;
        if (step1) step1.style.display = 'none';
        if (step2) step2.style.display = 'block';
        document.getElementById('ownPwdOtpCode')?.focus();
    } catch {
        showPwdModalAlert('ownPwdAlert', 'danger', 'Sunucuya bağlanırken bir hata oluştu.');
    } finally {
        if (btn) btn.disabled = false;
    }
}

async function submitOwnPasswordChange() {
    hidePwdModalAlert('ownPwdAlert');
    const kod = (document.getElementById('ownPwdOtpCode')?.value || '').trim();
    const yeniSifre = document.getElementById('ownPwdNew')?.value || '';
    const yeniSifreTekrar = document.getElementById('ownPwdConfirm')?.value || '';
    const btn = document.getElementById('ownPwdSaveBtn');

    if (kod.length !== 6) {
        showPwdModalAlert('ownPwdAlert', 'danger', 'Lütfen 6 haneli doğrulama kodunu girin.');
        return;
    }
    if (yeniSifre.length < 8) {
        showPwdModalAlert('ownPwdAlert', 'danger', 'Yeni şifre en az 8 karakter olmalıdır.');
        return;
    }
    if (yeniSifre !== yeniSifreTekrar) {
        showPwdModalAlert('ownPwdAlert', 'danger', 'Yeni şifre ile tekrarı uyuşmuyor.');
        return;
    }

    if (btn) btn.disabled = true;
    try {
        const body = new URLSearchParams();
        body.append('kod', kod);
        body.append('yeniSifre', yeniSifre);
        body.append('yeniSifreTekrar', yeniSifreTekrar);
        const resp = await fetch('?handler=VerifyOwnPasswordChange', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/x-www-form-urlencoded; charset=UTF-8',
                'RequestVerificationToken': getAntiForgeryToken('#view-profile')
            },
            body: body.toString()
        });
        const data = await resp.json();
        if (!data.ok) {
            showPwdModalAlert('ownPwdAlert', 'danger', data.message || 'Şifre güncellenemedi.');
            return;
        }

        const curEl = document.getElementById('ownPwdCurrent');
        if (curEl) curEl.value = '';
        resetOwnPasswordModal();
        Swal.fire({ icon: 'success', title: 'Başarılı', text: data.message, confirmButtonText: 'Tamam' });
    } catch {
        showPwdModalAlert('ownPwdAlert', 'danger', 'Şifre güncellenirken sunucu hatası oluştu.');
    } finally {
        if (btn) btn.disabled = false;
    }
}

function resetAdminPasswordModalStep() {
    hidePwdModalAlert('adminPwdAlert');
    const step1 = document.getElementById('adminPwdStep1');
    const step2 = document.getElementById('adminPwdStep2');
    if (step1) step1.style.display = 'block';
    if (step2) step2.style.display = 'none';
    const otpEl = document.getElementById('adminPwdOtpCode');
    const newEl = document.getElementById('adminPwdNew');
    const confirmEl = document.getElementById('adminPwdConfirm');
    if (otpEl) otpEl.value = '';
    if (newEl) newEl.value = '';
    if (confirmEl) confirmEl.value = '';
}

function openAdminChangePasswordModal(btn) {
    hidePwdModalAlert('adminPwdAlert');
    const userId = btn.getAttribute('data-user-id') || '';
    const userName = btn.getAttribute('data-user-name') || '';
    const userEmail = btn.getAttribute('data-user-email') || '';

    const idEl = document.getElementById('adminPwdTargetUserId');
    const infoEl = document.getElementById('adminPwdTargetInfo');
    const secretEl = document.getElementById('adminPwdConfirmSecret');

    if (idEl) idEl.value = userId;
    if (infoEl) infoEl.textContent = userEmail ? `${userName} (${userEmail})` : userName;
    if (secretEl) secretEl.value = '';
    resetAdminPasswordModalStep();

    const modalEl = document.getElementById('adminChangePasswordModal');
    if (modalEl) {
        const modal = bootstrap.Modal.getInstance(modalEl) || new bootstrap.Modal(modalEl);
        modal.show();
    }
}

async function sendAdminPasswordCode() {
    hidePwdModalAlert('adminPwdAlert');
    const targetUserId = document.getElementById('adminPwdTargetUserId')?.value || '';
    const adminOnaySifresi = document.getElementById('adminPwdConfirmSecret')?.value || '';
    const btn = document.getElementById('adminPwdSendCodeBtn');

    if (!adminOnaySifresi.trim()) {
        showPwdModalAlert('adminPwdAlert', 'danger', 'Devam etmek için kendi Süper Kullanıcı şifrenizi girin.');
        return;
    }

    if (btn) btn.disabled = true;
    try {
        const body = new URLSearchParams();
        body.append('targetUserId', targetUserId);
        body.append('adminOnaySifresi', adminOnaySifresi);
        const resp = await fetch('?handler=SendAdminPasswordCode', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/x-www-form-urlencoded; charset=UTF-8',
                'RequestVerificationToken': getAntiForgeryToken('#adminChangePasswordModal')
            },
            body: body.toString()
        });
        const data = await resp.json();
        if (!data.ok) {
            showPwdModalAlert('adminPwdAlert', 'danger', data.message || 'Doğrulama kodu gönderilemedi.');
            return;
        }

        const step1 = document.getElementById('adminPwdStep1');
        const step2 = document.getElementById('adminPwdStep2');
        const infoEl = document.getElementById('adminPwdSentEmailInfo');
        if (infoEl) infoEl.textContent = data.message || `${data.maskedEmail} adresine kod gönderildi.`;
        if (step1) step1.style.display = 'none';
        if (step2) step2.style.display = 'block';
        document.getElementById('adminPwdOtpCode')?.focus();
    } catch {
        showPwdModalAlert('adminPwdAlert', 'danger', 'Sunucuya bağlanırken bir hata oluştu.');
    } finally {
        if (btn) btn.disabled = false;
    }
}

async function submitAdminPasswordChange() {
    hidePwdModalAlert('adminPwdAlert');
    const targetUserId = document.getElementById('adminPwdTargetUserId')?.value || '';
    const kod = (document.getElementById('adminPwdOtpCode')?.value || '').trim();
    const yeniSifre = document.getElementById('adminPwdNew')?.value || '';
    const yeniSifreTekrar = document.getElementById('adminPwdConfirm')?.value || '';
    const btn = document.getElementById('adminPwdSaveBtn');

    if (kod.length !== 6) {
        showPwdModalAlert('adminPwdAlert', 'danger', 'Lütfen kullanıcıya gönderilen 6 haneli doğrulama kodunu girin.');
        return;
    }
    if (yeniSifre.length < 8) {
        showPwdModalAlert('adminPwdAlert', 'danger', 'Yeni şifre en az 8 karakter olmalıdır.');
        return;
    }
    if (yeniSifre !== yeniSifreTekrar) {
        showPwdModalAlert('adminPwdAlert', 'danger', 'Yeni şifre ile tekrarı uyuşmuyor.');
        return;
    }

    if (btn) btn.disabled = true;
    try {
        const body = new URLSearchParams();
        body.append('targetUserId', targetUserId);
        body.append('kod', kod);
        body.append('yeniSifre', yeniSifre);
        body.append('yeniSifreTekrar', yeniSifreTekrar);
        const resp = await fetch('?handler=VerifyAdminPasswordChange', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/x-www-form-urlencoded; charset=UTF-8',
                'RequestVerificationToken': getAntiForgeryToken('#adminChangePasswordModal')
            },
            body: body.toString()
        });
        const data = await resp.json();
        if (!data.ok) {
            showPwdModalAlert('adminPwdAlert', 'danger', data.message || 'Şifre güncellenemedi.');
            return;
        }

        const modalEl = document.getElementById('adminChangePasswordModal');
        if (modalEl) {
            (bootstrap.Modal.getInstance(modalEl) || new bootstrap.Modal(modalEl)).hide();
        }
        Swal.fire({ icon: 'success', title: 'Başarılı', text: data.message, confirmButtonText: 'Tamam' });
    } catch {
        showPwdModalAlert('adminPwdAlert', 'danger', 'Şifre güncellenirken sunucu hatası oluştu.');
    } finally {
        if (btn) btn.disabled = false;
    }
}
