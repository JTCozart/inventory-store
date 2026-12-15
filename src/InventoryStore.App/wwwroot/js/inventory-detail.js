/* Inventory item detail/edit modal */

let _currentItemId = null;
let _needsReload = false;
let _detailModal = null;
let _editModal = null;
let _editItemId = null;
let _editTagInput = null;
let _canWrite = false;
let _currentItemData = null;
let _currentSdsRows = [];

const _SWATCH_COLORS = ['#0d6efd','#198754','#dc3545','#ffc107','#fd7e14','#6f42c1','#d63384','#0dcaf0','#20c997','#6c757d','#212529'];

document.addEventListener('DOMContentLoaded', () => {
    // Row click -> open modal in view mode
    document.querySelectorAll('.inventory-row').forEach(row => {
        row.addEventListener('click', () => openItemModal(parseInt(row.dataset.itemId)));
    });

    // Close -> reload if data changed
    const el = document.getElementById('itemDetailModal');
    if (el) {
        _detailModal = new bootstrap.Modal(el);
        _canWrite = el.dataset.canWrite === '1';
        el.addEventListener('hidden.bs.modal', () => {
            if (_needsReload) { showFlashToast(t('Changes saved.')); location.reload(); }
        });
    }
});

async function openItemModal(id) {
    _currentItemId = id;
    _needsReload = false;
    clearJobNumber('co-job');
    clearJobNumber('adjust-job');

    setLoading(true);
    showViewMode(false);

    _detailModal.show();
    await refreshModal();
}

async function refreshModal() {
    try {
        const res = await fetch(`/Inventory?handler=ItemStatus&id=${_currentItemId}`);
        if (!res.ok) throw new Error('Failed to load item');
        const status = await res.json();
        populateView(status);
        setLoading(false);
    } catch (e) {
        showAlert('modal-alert', t('Failed to load item details.'), 'danger');
        setLoading(false);
    }
}

function populateView(s) {
    _currentItemData = s;
    activateTab('view-tab-general-btn');
    const isReusable = s.itemType === 'Reusable';
    const isKit = s.itemType === 'Kit';

    // Header
    document.getElementById('modal-item-name').textContent = s.name;
    const typeBadge = document.getElementById('modal-type-badge');
    typeBadge.textContent = t(s.itemType);
    typeBadge.className = `badge ms-2 ${isReusable ? 'bg-info' : isKit ? 'bg-dark' : 'bg-secondary'}`;
    // Title stock badge: red when nothing is available, yellow when low.
    const stockBadge = document.getElementById('modal-stock-badge');
    // For kits the "stock" is how many whole kits can be built (availableQuantity).
    const availForBadge = (isReusable || isKit) ? s.availableQuantity : s.quantity;
    if (availForBadge <= 0) {
        stockBadge.className = 'badge bg-danger ms-1';
        stockBadge.textContent = t('Out of Stock');
        stockBadge.classList.remove('d-none');
    } else if (s.isLowStock) {
        stockBadge.className = 'badge bg-warning text-dark ms-1';
        stockBadge.textContent = t('Low Stock');
        stockBadge.classList.remove('d-none');
    } else {
        stockBadge.classList.add('d-none');
    }
    if (_canWrite) {
        var editBtn = document.getElementById('btn-switch-edit');
        editBtn.onclick = function(e) {
            e.preventDefault();
            // Close the view modal first so the two never stack, then open edit.
            const detailEl = document.getElementById('itemDetailModal');
            detailEl.addEventListener('hidden.bs.modal', function onHidden() {
                detailEl.removeEventListener('hidden.bs.modal', onHidden);
                openEditModal(s.id);
            });
            _detailModal.hide();
        };
        editBtn.classList.remove('d-none');
    }

    // Stats - labelled differently per type. For consumables the single
    // quantity is "In Stock"; reusables break it into Total/Available/Out/Lost.
    // Kits show their buildable count as the headline number; consumables/reusables show stock.
    document.getElementById('modal-stat-qty').textContent = isKit ? s.buildableQuantity : s.quantity;
    document.getElementById('modal-stat-qty-label').textContent = isReusable ? t('Total') : isKit ? t('Kits Available') : t('In Stock');
    document.getElementById('modal-stat-min').textContent = s.minimumQuantity;

    const availCol = document.getElementById('stat-available-col');
    const outCol   = document.getElementById('stat-out-col');
    const lostCol  = document.getElementById('stat-lost-col');
    availCol.classList.toggle('d-none', !isReusable);
    outCol.classList.toggle('d-none', !isReusable);
    lostCol.classList.toggle('d-none', !isReusable);
    if (isReusable) {
        document.getElementById('modal-stat-available').textContent = s.availableQuantity;
        document.getElementById('modal-stat-out').textContent = s.checkedOutCount;
        document.getElementById('modal-stat-lost').textContent = s.lostCount;
    }

    // Colour the headline stock number by health (Available for reusables, In Stock for consumables).
    const available = (isReusable || isKit) ? s.availableQuantity : s.quantity;
    const headlineEl = isReusable
        ? document.getElementById('modal-stat-available')
        : document.getElementById('modal-stat-qty');
    headlineEl.classList.remove('text-success', 'text-warning', 'text-danger');
    let healthClass;
    if (available <= 0)    healthClass = 'text-danger';
    else if (s.isLowStock) healthClass = 'text-warning';
    else                   healthClass = 'text-success';
    // Reusables and kits always tint the headline; consumables stay neutral when healthy.
    if (isReusable || isKit || available <= 0 || s.isLowStock) headlineEl.classList.add(healthClass);

    // Product image drives the two-column top layout: when present the image takes
    // the left column and info fills the remaining 8 cols; otherwise info is full width.
    const imageCol  = document.getElementById('modal-image-col');
    const infoCol   = document.getElementById('modal-info-col');
    const itemImage = document.getElementById('modal-item-image');
    if (s.metadataImageUrl) {
        itemImage.src = s.metadataImageUrl;
        imageCol.classList.remove('d-none');
        infoCol.classList.add('col-md-8');
    } else {
        imageCol.classList.add('d-none');
        infoCol.classList.remove('col-md-8');
    }

    // Details
    document.getElementById('modal-detail-location').textContent = s.location || '-';
    document.getElementById('modal-detail-sku').textContent = s.sku || '-';

    // Category - show as a coloured pill when set
    const catDt = document.getElementById('lbl-category');
    const catDd = document.getElementById('modal-detail-category');
    if (s.categoryName) {
        const color = s.categoryColor || '#6c757d';
        catDd.innerHTML = `<span class="badge rounded-pill" style="background:${esc(color)}">${esc(s.categoryName)}</span>`;
        catDt.classList.remove('d-none');
        catDd.classList.remove('d-none');
    } else {
        catDt.classList.add('d-none');
        catDd.classList.add('d-none');
    }

    // Expiry - a consumable concern; colour-code expired / expiring soon
    const expDt = document.getElementById('lbl-expiry');
    const expDd = document.getElementById('modal-detail-expiry');
    if (!isReusable && s.expiryDate) {
        expDd.innerHTML = formatExpiry(s.expiryDate);
        expDt.classList.remove('d-none');
        expDd.classList.remove('d-none');
    } else {
        expDt.classList.add('d-none');
        expDd.classList.add('d-none');
    }

    // Tags - coloured pills; hide the whole section when the item has none.
    const tagsBlock = document.getElementById('modal-tags-block');
    const tagsEl    = document.getElementById('modal-detail-tags');
    if (tagsBlock && tagsEl) {
        if (s.tags && s.tags.length) {
            tagsEl.innerHTML = s.tags.map(t => window.tagPillHtml(t.name)).join('');
            tagsBlock.classList.remove('d-none');
        } else {
            tagsBlock.classList.add('d-none');
        }
    }

    const descBlock = document.getElementById('modal-desc-block');
    const descDd    = document.getElementById('modal-detail-desc');
    if (s.description) {
        descDd.textContent = s.description;
        descBlock.classList.remove('d-none');
    } else {
        descBlock.classList.add('d-none');
    }

    // Scan warning is safety-relevant: surface it as a banner at the top, not a quiet row.
    const warnBanner = document.getElementById('modal-warning-banner');
    const warnText   = document.getElementById('modal-warning-text');
    if (s.scanWarning) {
        warnText.textContent = s.scanWarning;
        warnBanner.classList.remove('d-none');
    } else {
        warnBanner.classList.add('d-none');
    }

    // Actions - one section per item type.
    document.getElementById('actions-reusable').classList.toggle('d-none', !isReusable);
    document.getElementById('actions-consumable').classList.toggle('d-none', !(!isReusable && !isKit));
    document.getElementById('actions-kit').classList.toggle('d-none', !isKit);

    if (isReusable) {
        buildActiveCheckouts(s.activeCheckouts || []);
        buildLostCheckouts(s.lostCheckouts || []);
    }
    if (isKit) {
        populateKitView(s);
    }

    // SDS module: reveal the "View SDS Info" button only when this item has data attached.
    setupViewSds(s.id);
    // Cost module: show the cost line when this item has a unit cost on file.
    setupViewCost(s);
    // Maintenance module: schedule/out-return tab + due/overdue banner.
    setupViewMaintenance(s);
    setupViewJobs(s);

    document.getElementById('modal-content').classList.remove('d-none');
}

function buildActiveCheckouts(checkouts) {
    const list = document.getElementById('active-checkouts-list');
    if (!checkouts.length) {
        list.innerHTML = '<p class="text-muted small">' + t('No active checkouts.') + '</p>';
        return;
    }
    list.innerHTML = checkouts.map(c => {
        const daysOut = Math.floor((Date.now() - new Date(c.checkedOutAt)) / 86400000);
        const dayLabel = daysOut === 0 ? t('today') : tn(daysOut, '{0} day ago', '{0} days ago');
        return `
        <div class="border rounded p-2 mb-2">
            <div class="d-flex justify-content-between align-items-start flex-wrap gap-2">
                <div>
                    <strong>${esc(c.checkedOutBy)}</strong>
                    <span class="badge bg-secondary ms-1">x${c.quantity}</span>
                    <span class="text-muted small ms-2">${dayLabel}</span>
                    ${c.jobNumber ? `<span class="badge text-bg-light border ms-2">${t('Job {0}', esc(c.jobNumber))}</span>` : ''}
                    ${c.notes ? `<span class="text-muted small ms-2">${esc(c.notes)}</span>` : ''}
                </div>
                ${_canWrite ? `
                <div class="d-flex gap-2 align-items-center flex-wrap">
                    <input type="text" id="ci-notes-${c.id}" class="form-control form-control-sm"
                           style="width:140px" placeholder="${esc(t('Notes'))}">
                    <button class="btn btn-sm btn-outline-success"
                            onclick="handleCheckIn(${c.id})">
                        <i class="bi bi-box-arrow-in-down me-1"></i>${t('Check In')}
                    </button>
                    <button class="btn btn-sm btn-outline-danger"
                            onclick="handleMarkLost(${c.id})">
                        <i class="bi bi-x-circle me-1"></i>${t('Mark Lost')}
                    </button>
                </div>` : ''}
            </div>
        </div>`;
    }).join('');
}

function buildLostCheckouts(checkouts) {
    const section = document.getElementById('lost-checkouts-section');
    if (!section) return;
    if (!checkouts.length) {
        section.classList.add('d-none');
        return;
    }
    section.classList.remove('d-none');
    const list = document.getElementById('lost-checkouts-list');
    list.innerHTML = checkouts.map(c => {
        const lostAt = c.checkedInAt ? window.fmtUtc(c.checkedInAt, 'date') : '-';
        return `
        <div class="border rounded p-2 mb-2 border-danger-subtle">
            <div class="d-flex justify-content-between align-items-start flex-wrap gap-2">
                <div>
                    <strong>${esc(c.checkedOutBy)}</strong>
                    <span class="badge bg-secondary ms-1">x${c.quantity}</span>
                    <span class="text-muted small ms-2">${t('lost {0}', lostAt)}</span>
                    ${c.jobNumber ? `<span class="badge text-bg-light border ms-2">${t('Job {0}', esc(c.jobNumber))}</span>` : ''}
                    ${c.notes ? `<span class="text-muted small ms-2">${esc(c.notes)}</span>` : ''}
                </div>
                ${_canWrite ? `
                <div class="d-flex gap-2 align-items-center flex-wrap">
                    <input type="text" id="found-notes-${c.id}" class="form-control form-control-sm"
                           style="width:140px" placeholder="${esc(t('Notes'))}">
                    <button class="btn btn-sm btn-outline-success"
                            onclick="handleMarkFound(${c.id})">
                        <i class="bi bi-check-circle me-1"></i>${t('Mark Found')}
                    </button>
                </div>` : ''}
            </div>
        </div>`;
    }).join('');
}

function showViewMode() {
    document.getElementById('modal-view-body').classList.remove('d-none');
    document.getElementById('modal-view-footer').classList.add('d-none');
}

async function handleCheckOut() {
    const by       = document.getElementById('co-by').value.trim();
    const clientId = parseInt(document.getElementById('co-client-id').value) || null;
    const qty      = parseInt(document.getElementById('co-qty').value) || 1;
    const notes    = document.getElementById('co-notes').value.trim();
    const err      = document.getElementById('co-client-err');

    if (!by) {
        err.classList.remove('d-none');
        document.getElementById('co-by').focus();
        return;
    }
    err.classList.add('d-none');

    const res = await apiPost('CheckOutItem', { itemId: _currentItemId, checkedOutBy: by, clientId, quantity: qty, notes, jobNumber: jobNumberFrom('co-job') });
    if (res.success) {
        document.getElementById('co-by').value = '';
        document.getElementById('co-client-id').value = '';
        document.getElementById('co-client-dd').classList.add('d-none');
        document.getElementById('co-notes').value = '';
        clearJobNumber('co-job');
        document.getElementById('co-qty').value = '1';
        showAlert('modal-alert', t('Checked out successfully.'), 'success');
        _needsReload = true;
        await refreshModal();
    } else {
        showAlert('modal-alert', res.error || t('Check out failed.'), 'danger');
    }
}

async function handleCheckIn(recordId) {
    const notes = (document.getElementById(`ci-notes-${recordId}`)?.value || '').trim();
    const res = await apiPost('CheckInItem', { recordId, notes });
    if (res.success) {
        showAlert('modal-alert', t('Checked in successfully.'), 'success');
        _needsReload = true;
        await refreshModal();
    } else {
        showAlert('modal-alert', res.error || t('Check in failed.'), 'danger');
    }
}

async function handleMarkLost(recordId) {
    const notes = (document.getElementById(`ci-notes-${recordId}`)?.value || '').trim();
    const res = await apiPost('MarkLostItem', { recordId, notes });
    if (res.success) {
        showAlert('modal-alert', t('Marked as lost.'), 'success');
        _needsReload = true;
        await refreshModal();
    } else {
        showAlert('modal-alert', res.error || t('Action failed.'), 'danger');
    }
}

async function handleMarkFound(recordId) {
    const notes = (document.getElementById(`found-notes-${recordId}`)?.value || '').trim();
    const res = await apiPost('MarkFoundItem', { recordId, notes });
    if (res.success) {
        showAlert('modal-alert', t('Marked as found.'), 'success');
        _needsReload = true;
        await refreshModal();
    } else {
        showAlert('modal-alert', res.error || t('Action failed.'), 'danger');
    }
}

// Consume (−) and restock (+) share one quantity/notes control in the detail modal.
async function handleConsume() {
    const qty   = parseInt(document.getElementById('adjust-qty').value) || 1;
    const notes = document.getElementById('adjust-notes').value.trim();
    const res = await apiPost('ConsumeItem', { itemId: _currentItemId, quantity: qty, notes, jobNumber: jobNumberFrom('adjust-job') });
    if (res.success) {
        document.getElementById('adjust-notes').value = '';
        clearJobNumber('adjust-job');
        document.getElementById('adjust-qty').value = '1';
        _needsReload = true;
        await refreshModal();
        // Glow the stock number red instead of a banner that shifts the buttons.
        flashStat('modal-stat-qty', 'down');
    } else {
        showAlert('modal-alert', res.error || t('Consume failed.'), 'danger');
    }
}

async function handleRestock() {
    const qty   = parseInt(document.getElementById('adjust-qty').value) || 1;
    const notes = document.getElementById('adjust-notes').value.trim();
    const res = await apiPost('RestockItem', { itemId: _currentItemId, quantity: qty, notes });
    if (res.success) clearJobNumber('adjust-job');
    if (res.success) {
        document.getElementById('adjust-notes').value = '';
        document.getElementById('adjust-qty').value = '1';
        _needsReload = true;
        await refreshModal();
        // Glow the stock number green instead of a banner that shifts the buttons.
        flashStat('modal-stat-qty', 'up');
    } else {
        showAlert('modal-alert', res.error || t('Restock failed.'), 'danger');
    }
}


// ── Kit detail view ───────────────────────────────────────────────────────────

// Renders the read-only contents + whole-kit actions into #actions-kit.
function populateKitView(s) {
    const canWrite = document.getElementById('actions-kit').dataset.canWrite === '1';
    const comps = s.components || [];
    const checkouts = s.activeKitCheckouts || [];

    const memberRows = comps.length ? comps.map(c => {
        const typeBadge = c.itemType === 'Reusable'
            ? `<span class="badge bg-info">${t('Reusable')}</span>`
            : `<span class="badge bg-secondary">${t('Consumable')}</span>`;
        const short = c.availableQuantity < c.perKitQuantity;
        return `<tr>
            <td>${esc(c.name)}</td>
            <td>${typeBadge}</td>
            <td class="text-end">${c.perKitQuantity}</td>
            <td class="text-end ${short ? 'text-danger fw-semibold' : ''}">${c.availableQuantity}</td>
        </tr>`;
    }).join('') : `<tr><td colspan="4" class="text-muted">${t('No items in this kit yet. Use Edit to add some.')}</td></tr>`;

    const membersTable = `
        <h6 class="fw-semibold mb-2">${t('Kit Contents')}</h6>
        <div class="table-responsive mb-3">
            <table class="table table-sm align-middle mb-0">
                <thead class="table-light"><tr>
                    <th>${t('Item')}</th><th>${t('Type')}</th><th class="text-end">${t('Per Kit')}</th><th class="text-end">${t('Available')}</th>
                </tr></thead>
                <tbody>${memberRows}</tbody>
            </table>
        </div>`;

    const checkoutsHtml = checkouts.length ? `
        <h6 class="fw-semibold mb-2">${t('Checked-out Kits')}</h6>
        <div class="mb-3">${checkouts.map(k => {
            const when = window.fmtUtc(k.checkedOutAt, 'date');
            return `<div class="border rounded p-2 mb-2 d-flex justify-content-between align-items-center flex-wrap gap-2">
                <div><strong>${esc(k.checkedOutBy)}</strong>
                    <span class="badge bg-secondary ms-1">x${k.quantity}</span>
                    <span class="text-muted small ms-2">${when}</span></div>
                ${canWrite ? `<div class="d-flex gap-2">
                    <button class="btn btn-sm btn-outline-success" onclick="handleKitCheckin(${k.id})"><i class="bi bi-box-arrow-in-down me-1"></i>${t('Check In')}</button>
                    <button class="btn btn-sm btn-outline-danger" onclick="handleKitLost(${k.id})"><i class="bi bi-x-circle me-1"></i>${t('Mark Lost')}</button>
                </div>` : ''}
            </div>`;
        }).join('')}</div>` : '';

    const actionPanel = canWrite ? `
        <div id="kit-shortage" class="alert alert-warning d-none"></div>
        <h6 class="fw-semibold mb-2">${t('Check Out Kit')}</h6>
        ${window.modules && window.modules.jobs ? `<div class="mb-2"><label class="form-label small mb-1" for="kit-co-job">${t('Job number')}</label>
            <input type="text" id="kit-co-job" class="form-control form-control-sm" maxlength="50" placeholder="${esc(t('Optional'))}" autocomplete="off"></div>` : ''}
        <div class="row g-2 mb-3 align-items-end">
            <div class="col"><label class="form-label small mb-1">${t('Borrower')}</label>
                <input type="text" id="kit-co-by" class="form-control form-control-sm" placeholder="${esc(t('Name'))}"></div>
            <div class="col-2"><label class="form-label small mb-1">${t('Kits')}</label>
                <input type="number" id="kit-co-qty" class="form-control form-control-sm" value="1" min="1"></div>
            <div class="col-auto"><button class="btn btn-sm btn-primary" onclick="handleKitCheckout()">
                <i class="bi bi-box-arrow-up-right me-1"></i>${t('Check Out')}</button></div>
        </div>
    ` : '';

    document.getElementById('actions-kit').innerHTML = membersTable + checkoutsHtml + actionPanel;
}

// POSTs JSON to a /api/inventory/kit/* endpoint. Resolves to the parsed body, or throws the
// server's plain-text message so callers can surface it.
async function kitApiPost(path, body) {
    const res = await fetch('/api/inventory/kit/' + path, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        credentials: 'include',
        body: JSON.stringify(body)
    });
    if (!res.ok) {
        let text = (await res.text() || '').trim();
        if (!text || text.charAt(0) === '<') text = t('Something went wrong ({0}).', res.status);
        throw text;
    }
    try { return await res.json(); } catch { return {}; }
}

async function kitApiGet(path) {
    const res = await fetch('/api/inventory/kit/' + path, { credentials: 'include' });
    if (!res.ok) return null;
    try { return await res.json(); } catch { return null; }
}

function kitShortageHtml(result) {
    const lines = (result.shortages || []).map(sh =>
        `<li>${t('{0}: need {1}, {2} available', esc(sh.name), sh.required, sh.available)}</li>`).join('');
    return `<div class="fw-semibold mb-1"><i class="bi bi-exclamation-triangle me-1"></i>${t('Some items are short')}</div>
        <ul class="mb-0 small">${lines}</ul>`;
}

// Runs a kit checkout/consume, handling the "needs confirmation" shortage flow. `path` is
// 'checkout' or 'consume'; `body` carries the kit id/qty (+ borrower for checkout).
async function runKitAction(path, body, successMsg) {
    const box = document.getElementById('kit-shortage');
    try {
        let result = await kitApiPost(path, body);
        if (result.needsConfirmation) {
            if (!result.allowPartial) {
                // Whole-only kit: block and explain. Cancel is the only way out.
                box.className = 'alert alert-danger';
                box.innerHTML = kitShortageHtml(result) +
                    `<div class="small mt-1">${t('This kit must be complete to proceed.')}</div>`;
                box.classList.remove('d-none');
                return;
            }
            // Partials allowed: offer to proceed with what's available.
            box.className = 'alert alert-warning';
            box.innerHTML = kitShortageHtml(result) +
                `<div class="mt-2 d-flex gap-2">
                    <button class="btn btn-sm btn-warning" id="kit-partial-go"><i class="bi bi-check2 me-1"></i>${t('Proceed with available')}</button>
                    <button class="btn btn-sm btn-outline-secondary" onclick="document.getElementById('kit-shortage').classList.add('d-none')">${t('Cancel')}</button>
                </div>`;
            box.classList.remove('d-none');
            document.getElementById('kit-partial-go').onclick = async () => {
                box.classList.add('d-none');
                try {
                    await kitApiPost(path, Object.assign({}, body, { allowPartialFallback: true }));
                    showAlert('modal-alert', successMsg, 'success');
                    _needsReload = true;
                    await refreshModal();
                } catch (msg) { showAlert('modal-alert', msg || t('Action failed.'), 'danger'); }
            };
            return;
        }
        box.classList.add('d-none');
        showAlert('modal-alert', successMsg, 'success');
        _needsReload = true;
        await refreshModal();
    } catch (msg) {
        showAlert('modal-alert', msg || t('Action failed.'), 'danger');
    }
}

window.handleKitCheckout = function () {
    const by  = (document.getElementById('kit-co-by').value || '').trim();
    const qty = parseInt(document.getElementById('kit-co-qty').value) || 1;
    if (!by) { showAlert('modal-alert', t('Enter a borrower name first.'), 'warning'); return; }
    runKitAction('checkout', { kitId: _currentItemId, quantity: qty, checkedOutBy: by, jobNumber: jobNumberFrom('kit-co-job') }, t('Kit checked out.'));
};

async function doKitCheckin(kitCheckoutId, usage) {
    try {
        await kitApiPost('checkin', usage ? { kitCheckoutId, usage } : { kitCheckoutId });
        showAlert('modal-alert', t('Kit checked in.'), 'success');
        _needsReload = true;
        await refreshModal();
    } catch (msg) { showAlert('modal-alert', msg || t('Check in failed.'), 'danger'); }
}

window.handleKitCheckin = async function (kitCheckoutId) {
    // When reconciliation is on, ask how many consumables were used before checking in.
    const meta = await kitApiGet('reconcile/meta/' + kitCheckoutId);
    if (!meta || !meta.enabled || !(meta.lines || []).length) { doKitCheckin(kitCheckoutId, null); return; }
    showKitReconcileModal(kitCheckoutId, meta.mode || 'used', meta.lines);
};

// Modal listing each consumable with a +/- stepper. The user counts up from zero. "used" mode
// counts what got used; "remain" mode counts what came back unused. Confirm reconciles inline;
// Skip checks in and flags the kit for the reconciliation report.
function showKitReconcileModal(kitCheckoutId, mode, lines) {
    const existing = document.getElementById('kit-recon-modal');
    if (existing) existing.parentNode.removeChild(existing);

    const remainMode = (mode === 'remain');
    const title = remainMode ? t('How many came back unused?') : t('How many did you use?');

    const rows = lines.map(l =>
        `<div class="d-flex align-items-center justify-content-between border-bottom py-2" data-id="${l.consumableItemId}" data-alloc="${l.allocatedQuantity}">
            <div class="me-2"><div class="fw-semibold">${esc(l.name)}</div>
            <div class="text-muted small">${t('{0} went out', l.allocatedQuantity)}</div></div>
            <div class="input-group input-group-sm" style="width:150px">
                <button class="btn btn-outline-secondary" type="button" onclick="kitReconStep(this,-1)">&minus;</button>
                <input type="number" class="form-control text-center kit-recon-input" value="0" min="0" max="${l.allocatedQuantity}">
                <button class="btn btn-outline-secondary" type="button" onclick="kitReconStep(this,1)">+</button>
            </div></div>`).join('');

    const html =
        `<div class="modal fade" id="kit-recon-modal" tabindex="-1" aria-hidden="true">
            <div class="modal-dialog modal-dialog-centered"><div class="modal-content">
                <div class="modal-header"><h5 class="modal-title">${title}</h5>
                <button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="${esc(t('Close'))}"></button></div>
                <div class="modal-body">${rows}</div>
                <div class="modal-footer">
                    <button type="button" class="btn btn-outline-secondary" id="kit-recon-skip">${t('Skip for now')}</button>
                    <button type="button" class="btn btn-primary" id="kit-recon-confirm">${esc(t('Confirm & check in'))}</button>
                </div></div></div></div>`;

    const wrap = document.createElement('div');
    wrap.innerHTML = html;
    document.body.appendChild(wrap.firstChild);

    const el = document.getElementById('kit-recon-modal');
    const modal = bootstrap.Modal.getOrCreateInstance(el);
    el.addEventListener('hidden.bs.modal', () => el.parentNode.removeChild(el));

    document.getElementById('kit-recon-confirm').onclick = () => {
        const usage = Array.from(el.querySelectorAll('[data-id]')).map(row => {
            const alloc = parseInt(row.dataset.alloc, 10) || 0;
            let n = parseInt(row.querySelector('.kit-recon-input').value, 10) || 0;
            n = Math.max(0, Math.min(alloc, n));
            return { consumableItemId: parseInt(row.dataset.id, 10), usedQuantity: remainMode ? (alloc - n) : n };
        });
        modal.hide();
        doKitCheckin(kitCheckoutId, usage);
    };
    document.getElementById('kit-recon-skip').onclick = () => { modal.hide(); doKitCheckin(kitCheckoutId, null); };

    modal.show();
}

window.kitReconStep = function (btn, delta) {
    const input = btn.parentElement.querySelector('.kit-recon-input');
    const max = parseInt(input.max, 10);
    let v = (parseInt(input.value, 10) || 0) + delta;
    input.value = Math.max(0, isNaN(max) ? v : Math.min(max, v));
};

window.handleKitLost = async function (kitCheckoutId) {
    try {
        await kitApiPost('lost', { kitCheckoutId });
        showAlert('modal-alert', t('Kit marked as lost.'), 'success');
        _needsReload = true;
        await refreshModal();
    } catch (msg) { showAlert('modal-alert', msg || t('Action failed.'), 'danger'); }
};

async function apiPost(handler, data) {
    const token = document.getElementById('af-token').value;
    const body  = new URLSearchParams(data);
    const res   = await fetch(`/Inventory?handler=${handler}`, {
        method: 'POST',
        headers: {
            'Content-Type': 'application/x-www-form-urlencoded',
            'RequestVerificationToken': token
        },
        body: body.toString()
    });
    if (!res.ok) return { success: false, error: t('Server error ({0})', res.status) };
    try { return await res.json(); } catch { return { success: false, error: t('Invalid response') }; }
}

function setLoading(show) {
    document.getElementById('modal-loading').classList.toggle('d-none', !show);
    if (show) document.getElementById('modal-content').classList.add('d-none');
}

function showAlert(elId, msg, type) {
    const el = document.getElementById(elId);
    if (!el) return;
    el.className = `alert alert-${type} mb-3`;
    el.textContent = msg;
    if (type === 'success') setTimeout(() => clearAlert(elId), 3000);
}

function clearAlert(elId) {
    const el = document.getElementById(elId);
    if (el) el.className = 'alert d-none mb-3';
}

// Briefly pulse a stat number to signal a change: green for an increase, red for a decrease.
function flashStat(elId, direction) {
    const el = document.getElementById(elId);
    if (!el) return;
    const cls = direction === 'up' ? 'stat-flash-up' : 'stat-flash-down';
    el.classList.remove('stat-flash-up', 'stat-flash-down');
    void el.offsetWidth; // force reflow so the animation restarts on repeat clicks
    el.classList.add(cls);
    setTimeout(() => el.classList.remove(cls), 1000);
}

function esc(str) {
    return String(str)
        .replace(/&/g, '&amp;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;')
        .replace(/"/g, '&quot;');
}

// Render an expiry date (yyyy-MM-dd) with a colour-coded badge when it is
// expired or expiring within 30 days, otherwise plain text.
function formatExpiry(dateStr) {
    const d = new Date(dateStr + 'T00:00:00');
    if (isNaN(d)) return esc(dateStr);
    const today = new Date(); today.setHours(0, 0, 0, 0);
    const daysLeft = Math.round((d - today) / 86400000);
    const pretty = d.toLocaleDateString(APP_LOCALE, { year: 'numeric', month: 'short', day: 'numeric' });
    if (daysLeft < 0) {
        return `<span class="badge bg-danger">${t('Expired')}</span> <span class="text-muted small">${esc(pretty)}</span>`;
    }
    if (daysLeft <= 30) {
        return `<span class="badge bg-warning text-dark">${tn(daysLeft, 'Expires in {0} day', 'Expires in {0} days')}</span> <span class="text-muted small">${esc(pretty)}</span>`;
    }
    return esc(pretty);
}

// ── Client typeahead for checkout ─────────────────────────────────────────────
var _coClientTimer = null;

window.onCoClientInput = function () {
    clearTimeout(_coClientTimer);
    document.getElementById('co-client-id').value = '';
    var q = (document.getElementById('co-by').value || '').trim();
    if (q.length < 1) { hideCoClientDd(); return; }
    _coClientTimer = setTimeout(function () {
        fetch('/api/clients/search?q=' + encodeURIComponent(q), { credentials: 'include' })
            .then(function (r) { return r.json(); })
            .then(function (clients) { showCoClientDd(clients, q); })
            .catch(function () { hideCoClientDd(); });
    }, 200);
};

function showCoClientDd(clients, query) {
    var dd = document.getElementById('co-client-dd');
    var escH = function (s) { return s == null ? '' : String(s).replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;').replace(/"/g,'&quot;'); };
    var rows = (clients || []).map(function (c) {
        return '<div class="px-2 py-1" style="cursor:pointer" ' +
            'onmousedown="selectCoClient(' + c.id + ',\'' + escH(c.displayName).replace(/'/g,"&#39;") + '\')"' +
            'onmouseover="this.classList.add(\'bg-body-secondary\')" onmouseout="this.classList.remove(\'bg-body-secondary\')">' +
            escH(c.displayName) + (c.phone ? '<span class="text-muted ms-2">' + escH(c.phone) + '</span>' : '') +
            '</div>';
    });
    rows.push('<div class="px-2 py-1 text-primary" style="cursor:pointer;border-top:1px solid var(--bs-border-color)" ' +
        'onmousedown="quickCreateCoClient(\'' + escH(query).replace(/'/g,"&#39;") + '\')"' +
        'onmouseover="this.classList.add(\'bg-body-secondary\')" onmouseout="this.classList.remove(\'bg-body-secondary\')">' +
        '<i class="bi bi-person-plus me-1"></i>' + t('Create "{0}"', escH(query)) + '</div>');
    dd.innerHTML = rows.join('');
    dd.classList.remove('d-none');
}

function hideCoClientDd() {
    document.getElementById('co-client-dd').classList.add('d-none');
}

window.selectCoClient = function (id, name) {
    document.getElementById('co-client-id').value = id;
    document.getElementById('co-by').value = name;
    hideCoClientDd();
};

window.quickCreateCoClient = function (name) {
    hideCoClientDd();
    fetch('/api/clients/quick-create', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        credentials: 'include',
        body: JSON.stringify({ name: name })
    })
    .then(function (r) { return r.json(); })
    .then(function (c) { selectCoClient(c.id, c.displayName); })
    .catch(function () {});
};

// ── Edit item modal ───────────────────────────────────────────────────────────

async function openEditModal(id) {
    _editItemId = id;
    const el = document.getElementById('editItemModal');
    if (!_editModal) _editModal = new bootstrap.Modal(el);

    document.getElementById('edit-loading').classList.remove('d-none');
    document.getElementById('edit-form').classList.add('d-none');
    document.getElementById('edit-alert').classList.add('d-none');
    document.getElementById('edit-save-btn').disabled = false;
    _editModal.show();

    try {
        const res = await fetch(`/Inventory?handler=EditItemData&id=${id}`);
        const data = await res.json();
        if (data.success) {
            populateEditForm(data);
            document.getElementById('edit-loading').classList.add('d-none');
            document.getElementById('edit-form').classList.remove('d-none');
        } else {
            showEditAlert(data.error || t('Failed to load item.'), 'danger');
            document.getElementById('edit-loading').classList.add('d-none');
        }
    } catch {
        showEditAlert(t('Network error loading item.'), 'danger');
        document.getElementById('edit-loading').classList.add('d-none');
    }
}

function populateEditForm(data) {
    const item = data.item;

    activateTab('edit-tab-general-btn');

    const typeDisplay = document.getElementById('edit-type-display');
    const isReusable = item.itemType === 'Reusable';
    const isKit = item.itemType === 'Kit';
    typeDisplay.innerHTML = isKit
        ? `<span class="badge bg-dark fs-6"><i class="bi bi-box-seam me-1"></i>${t('Kit')}</span>`
        : isReusable
            ? `<span class="badge bg-info fs-6"><i class="bi bi-arrow-repeat me-1"></i>${t('Reusable')}</span>`
            : `<span class="badge bg-secondary fs-6"><i class="bi bi-box me-1"></i>${t('Consumable')}</span>`;
    // Kits never convert to another type, so skip the convert affordance for them.
    if (isKit) {
        typeDisplay.innerHTML += `<p class="text-muted small mt-1 mb-0">${t('A kit is a bundle of other items; its type cannot be changed.')}</p>`;
    } else if (_canWrite) {
        const targetType = isReusable ? 'Consumable' : 'Reusable';
        const out  = isReusable ? (item.checkedOutCount || 0) : 0;
        const lost = isReusable ? (item.lostCount       || 0) : 0;
        const blocking = [];
        if (out  > 0) blocking.push(t('{0} checked out', out));
        if (lost > 0) blocking.push(t('{0} lost', lost));
        if (blocking.length) {
            typeDisplay.innerHTML +=
                `<p class="text-muted small mt-1 mb-0">
                    <i class="bi bi-arrow-left-right me-1"></i>${t('Convert to {0} — check in all units first ({1})', t(targetType), blocking.join(', '))}
                 </p>`;
        } else {
            typeDisplay.innerHTML +=
                `<div class="mt-2"><button type="button" class="btn btn-sm btn-outline-secondary"
                         id="convert-type-btn" data-target-type="${targetType}"
                         onclick="handleConvertTypeClick()">
                     <i class="bi bi-arrow-left-right me-1"></i>${t('Convert to {0}', t(targetType))}
                 </button></div>`;
        }
    } else {
        typeDisplay.innerHTML += `<p class="text-muted small mt-1 mb-0">${t('Item type cannot be changed after creation.')}</p>`;
    }

    // Type-aware fields: reusables track a total pool; expiry only applies to consumables.
    // Kits hold no stock of their own, so they hide quantity and expiry entirely.
    document.getElementById('edit-quantity-label').textContent = isReusable ? t('Total Quantity') : t('In Stock');
    document.getElementById('edit-quantity-col').classList.toggle('d-none', isKit);
    document.getElementById('edit-expiry-col').classList.toggle('d-none', isReusable || isKit);
    setupEditKit(item, isKit);

    // Safety context: for reusables, show what's currently out so the total isn't set
    // below outstanding checkouts by accident.
    const qtyHelp = document.getElementById('edit-quantity-help');
    if (isReusable) {
        const out  = item.checkedOutCount || 0;
        const lost = item.lostCount || 0;
        qtyHelp.textContent = t('{0} checked out · {1} lost · {2} available', out, lost, item.availableQuantity);
        qtyHelp.classList.remove('d-none');
    } else {
        qtyHelp.textContent = '';
        qtyHelp.classList.add('d-none');
    }

    // Reset product-match state; a fresh lookup during this edit will set it.
    const editMetaId = document.getElementById('edit-metadata-id');
    if (editMetaId) editMetaId.value = '';
    const editMatchBadge = document.getElementById('edit-match-badge');
    if (editMatchBadge) editMatchBadge.classList.add('d-none');

    document.getElementById('edit-name').value          = item.name || '';
    document.getElementById('edit-quantity').value      = item.quantity;
    document.getElementById('edit-min-quantity').value  = item.minimumQuantity;
    document.getElementById('edit-sku').value           = item.sku || '';
    document.getElementById('edit-location').value      = item.location || '';
    document.getElementById('edit-expiry').value        = item.expiryDate || '';
    document.getElementById('edit-scan-warning').value  = item.scanWarning || '';
    document.getElementById('edit-description').value   = item.description || '';

    const locList = document.getElementById('edit-location-list');
    locList.innerHTML = (data.locations || []).map(l => `<option value="${esc(l)}"></option>`).join('');

    const catSel = document.getElementById('edit-category');
    catSel.innerHTML = `<option value="">${t('-- None --')}</option>` +
        (data.categories || []).map(c =>
            `<option value="${c.id}"${item.categoryId === c.id ? ' selected' : ''}>${esc(c.name)}</option>`
        ).join('');

    initEditCategoryWidget();
    _editTagInput = initTagInput('edit-tags', data.tags || [], item.tags || []);
    setupEditSds(item);
    setupEditCost(item);
    setupEditMaintenance(item);
}

function initEditCategoryWidget() {
    const swatchContainer = document.getElementById('edit-new-cat-swatches');
    if (!swatchContainer.dataset.built) {
        swatchContainer.dataset.built = '1';
        const none = `<button type="button" class="swatch-btn" data-color="" title="${esc(t('None'))}" style="width:28px;height:28px;border-radius:4px;background:#f8f9fa;border:2px solid #dee2e6;"></button>`;
        const swatches = _SWATCH_COLORS.map(c =>
            `<button type="button" class="swatch-btn" data-color="${c}" title="${c}" style="width:28px;height:28px;border-radius:4px;background:${c};border:2px solid transparent;"></button>`
        ).join('');
        swatchContainer.innerHTML = none + swatches;

        const colorInput = document.getElementById('edit-new-cat-color');
        swatchContainer.querySelectorAll('.swatch-btn').forEach(btn => {
            btn.addEventListener('click', () => {
                const color = btn.dataset.color || '';
                colorInput.value = color;
                swatchContainer.querySelectorAll('.swatch-btn').forEach(b => {
                    const match = (b.dataset.color || '') === color;
                    b.style.border = match ? '2px solid #000' : '2px solid transparent';
                    if (b.dataset.color === '') b.style.border = match ? '2px solid #000' : '2px solid #dee2e6';
                });
            });
        });
    }

    const toggleBtn  = document.getElementById('edit-new-cat-btn');
    const form       = document.getElementById('edit-new-cat-form');
    const cancelBtn  = document.getElementById('edit-new-cat-cancel');
    const saveBtn    = document.getElementById('edit-new-cat-save');
    const nameInput  = document.getElementById('edit-new-cat-name');
    const colorInput = document.getElementById('edit-new-cat-color');
    const errorEl    = document.getElementById('edit-new-cat-error');
    const select     = document.getElementById('edit-category');

    function resetCatForm() {
        form.classList.add('d-none');
        nameInput.value = '';
        colorInput.value = '';
        errorEl.classList.add('d-none');
        swatchContainer.querySelectorAll('.swatch-btn').forEach(s => {
            s.style.border = s.dataset.color === '' ? '2px solid #dee2e6' : '2px solid transparent';
        });
    }

    const newToggle = toggleBtn.cloneNode(true);
    toggleBtn.replaceWith(newToggle);
    const newCancel = cancelBtn.cloneNode(true);
    cancelBtn.replaceWith(newCancel);
    const newSave = saveBtn.cloneNode(true);
    saveBtn.replaceWith(newSave);

    newToggle.addEventListener('click', () => {
        form.classList.toggle('d-none');
        if (!form.classList.contains('d-none')) nameInput.focus();
    });
    newCancel.addEventListener('click', resetCatForm);
    nameInput.addEventListener('keydown', e => { if (e.key === 'Enter') { e.preventDefault(); newSave.click(); } });

    newSave.addEventListener('click', async () => {
        const name = nameInput.value.trim();
        if (!name) { errorEl.textContent = t('Name is required.'); errorEl.classList.remove('d-none'); return; }
        newSave.disabled = true;
        errorEl.classList.add('d-none');
        try {
            const token = document.getElementById('af-token').value;
            const res = await fetch('/Inventory?handler=CreateCategory', {
                method: 'POST',
                headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
                body: new URLSearchParams({ name, color: colorInput.value, __RequestVerificationToken: token }).toString()
            });
            if (res.ok) {
                const cat = await res.json();
                select.appendChild(new Option(cat.name, cat.id, true, true));
                select.value = cat.id;
                resetCatForm();
            } else {
                errorEl.textContent = await res.text() || t('Failed to create category.');
                errorEl.classList.remove('d-none');
            }
        } catch {
            errorEl.textContent = t('Network error.');
            errorEl.classList.remove('d-none');
        } finally {
            newSave.disabled = false;
        }
    });
}

// ── Edit modal: kit contents editor ───────────────────────────────────────────

function setupEditKit(item, isKit) {
    const block = document.getElementById('edit-kit-block');
    if (!block) return;
    block.classList.toggle('d-none', !isKit);
    if (!isKit) return;
    document.getElementById('edit-kit-allow-partial').checked = !!item.allowPartial;
    document.getElementById('edit-kit-search').value = '';
    hideKitDd();
    renderKitMembers(item.components || []);
}

function kitMemberTypeBadge(type) {
    // type may arrive as a string ('Reusable') from the edit payload or a number from search.
    const reusable = type === 'Reusable' || type === 1;
    return reusable
        ? `<span class="badge bg-info">${t('Reusable')}</span>`
        : `<span class="badge bg-secondary">${t('Consumable')}</span>`;
}

function renderKitMembers(components) {
    const el = document.getElementById('edit-kit-members');
    if (!components.length) {
        el.innerHTML = `<div class="text-muted">${t('No items yet. Search above to add some.')}</div>`;
        return;
    }
    el.innerHTML = components.map(c => `
        <div class="d-flex align-items-center gap-2 border rounded p-2 mb-1">
            <span class="flex-grow-1">${esc(c.name)} ${kitMemberTypeBadge(c.itemType)}</span>
            <input type="number" class="form-control form-control-sm" style="width:72px" value="${c.perKitQuantity}" min="1"
                   onchange="changeKitMemberQty(${c.componentItemId}, this.value)">
            <span class="text-muted small">${t('per kit')}</span>
            <button class="btn btn-sm btn-outline-danger" title="${esc(t('Remove'))}" onclick="removeKitMember(${c.componentItemId})"><i class="bi bi-x"></i></button>
        </div>`).join('');
}

async function refreshKitMembers() {
    try {
        const res = await fetch(`/Inventory?handler=KitComponents&id=${_editItemId}`);
        const data = await res.json();
        if (data.success) renderKitMembers(data.components || []);
    } catch { /* leave the current list in place on a transient error */ }
}

var _kitSearchTimer = null;
window.onKitSearchInput = function () {
    clearTimeout(_kitSearchTimer);
    const q = (document.getElementById('edit-kit-search').value || '').trim();
    if (q.length < 2) { hideKitDd(); return; }
    _kitSearchTimer = setTimeout(function () {
        fetch('/api/inventory/search?q=' + encodeURIComponent(q), { credentials: 'include' })
            .then(r => r.json())
            .then(rows => showKitDd(rows || []))
            .catch(() => hideKitDd());
    }, 200);
};

function showKitDd(rows) {
    // Exclude kits (itemType 2) and the kit being edited; a kit can't contain another kit or itself.
    const candidates = rows.filter(r => r.itemType !== 2 && r.id !== _editItemId);
    const dd = document.getElementById('edit-kit-dd');
    if (!candidates.length) { hideKitDd(); return; }
    dd.innerHTML = candidates.map(r =>
        `<div class="px-2 py-1" style="cursor:pointer"
              onmousedown="addKitMember(${r.id})"
              onmouseover="this.classList.add('bg-body-secondary')" onmouseout="this.classList.remove('bg-body-secondary')">
            ${esc(r.name)} <span class="text-muted ms-1">${esc(r.sku || r.sKU || '')}</span>
        </div>`).join('');
    dd.classList.remove('d-none');
}

function hideKitDd() {
    const dd = document.getElementById('edit-kit-dd');
    if (dd) dd.classList.add('d-none');
}

window.addKitMember = async function (componentItemId) {
    hideKitDd();
    document.getElementById('edit-kit-search').value = '';
    const res = await apiPost('KitLink', { kitId: _editItemId, componentItemId, quantity: 1 });
    if (res.success) { await refreshKitMembers(); }
    else { showEditAlert(res.error || t('Could not add item to kit.'), 'danger'); }
};

window.removeKitMember = async function (componentItemId) {
    const res = await apiPost('KitUnlink', { kitId: _editItemId, componentItemId });
    if (res.success) { await refreshKitMembers(); }
    else { showEditAlert(res.error || t('Could not remove item.'), 'danger'); }
};

window.changeKitMemberQty = async function (componentItemId, value) {
    const qty = Math.max(1, parseInt(value) || 1);
    const res = await apiPost('KitSetQty', { kitId: _editItemId, componentItemId, quantity: qty });
    if (res.success) { await refreshKitMembers(); }
    else { showEditAlert(res.error || t('Could not update quantity.'), 'danger'); }
};

async function saveEditItem() {
    const saveBtn = document.getElementById('edit-save-btn');
    saveBtn.disabled = true;

    const name = document.getElementById('edit-name').value.trim();
    if (!name) {
        showEditAlert(t('Name is required.'), 'danger');
        saveBtn.disabled = false;
        return;
    }

    const token = document.getElementById('af-token').value;
    try {
        const res = await fetch('/Inventory?handler=EditItem', {
            method: 'POST',
            headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
            body: new URLSearchParams({
                id:                _editItemId,
                name,
                quantity:          document.getElementById('edit-quantity').value,
                minimumQuantity:   document.getElementById('edit-min-quantity').value,
                sku:               document.getElementById('edit-sku').value.trim(),
                location:          document.getElementById('edit-location').value.trim(),
                categoryId:        document.getElementById('edit-category').value,
                expiryDate:        document.getElementById('edit-expiry').value,
                scanWarning:       document.getElementById('edit-scan-warning').value.trim(),
                description:       document.getElementById('edit-description').value.trim(),
                selectedMetadataId: document.getElementById('edit-metadata-id').value,
                tags:              _editTagInput ? _editTagInput.getTags().join(',') : '',
                allowPartial:      document.getElementById('edit-kit-allow-partial').checked,
                __RequestVerificationToken: token
            }).toString()
        });
        const data = await res.json();
        if (data.success) {
            // Wait for the edit modal to fully close, then reopen the refreshed
            // view so the two never stack. Flag a list reload for when it closes.
            const editEl = document.getElementById('editItemModal');
            editEl.addEventListener('hidden.bs.modal', function onHidden() {
                editEl.removeEventListener('hidden.bs.modal', onHidden);
                openItemModal(_editItemId);
                _needsReload = true;
            });
            _editModal.hide();
        } else {
            showEditAlert(data.error || t('Save failed.'), 'danger');
            saveBtn.disabled = false;
        }
    } catch {
        showEditAlert(t('Network error.'), 'danger');
        saveBtn.disabled = false;
    }
}

function showEditAlert(msg, type) {
    const el = document.getElementById('edit-alert');
    el.className = `alert alert-${type} mb-3`;
    el.textContent = msg;
    el.classList.remove('d-none');
}

// ── Safety Data Sheets module ─────────────────────────────────────────────────

async function fetchItemSds(itemId) {
    try {
        const res = await fetch(`/api/sds/item/${itemId}`);
        if (!res.ok) return [];   // 404 when the module is disabled
        return await res.json();
    } catch { return []; }
}

// Shared SDS card markup, used by the edit panel, the view modal and lookups.
function sdsCardHtml(s) {
    const signal = s.signalWord
        ? `<span class="badge ${/danger/i.test(s.signalWord) ? 'bg-danger' : 'bg-warning text-dark'} me-2">${esc(t(s.signalWord))}</span>`
        : '';
    const cas = s.casNumber
        ? `<div class="small mb-1"><span class="text-muted">CAS:</span> ${esc(s.casNumber)}</div>` : '';
    const pics = s.pictograms
        ? `<div class="small mb-1"><span class="text-muted">${t('Pictograms:')}</span> ${esc(s.pictograms.split(';').map(p => t(p.trim())).join('; '))}</div>` : '';
    const hazards = s.hazardStatements
        ? `<div class="small mb-1"><span class="text-muted">${t('Hazards:')}</span><br>${esc(s.hazardStatements).replace(/\n/g, '<br>')}</div>` : '';
    const precaution = s.precautionaryStatements
        ? `<div class="small mb-1"><span class="text-muted">${t('Precautions:')}</span><br>${esc(s.precautionaryStatements).replace(/\n/g, '<br>')}</div>` : '';
    const link = s.sdsUrl
        ? `<a href="${esc(s.sdsUrl)}" target="_blank" class="btn btn-sm btn-outline-secondary mt-1"><i class="bi bi-box-arrow-up-right me-1"></i>${t('Open in PubChem')}</a>` : '';
    return `<div class="border rounded p-2 mb-2">
        <div class="d-flex align-items-center mb-1">${signal}<strong>${esc(s.chemicalName)}</strong></div>
        ${cas}${pics}${hazards}${precaution}${link}
    </div>`;
}

// Edit panel: reveal the SDS section, prefill the chemical name, show any attached data.
function setupEditSds(item) {
    const section = document.getElementById('edit-sds-section');
    if (!section) return;
    if (!(window.modules && window.modules.sds)) { section.classList.add('d-none'); setTabVisible('edit-tab-safety', false); return; }
    section.classList.remove('d-none');
    setTabVisible('edit-tab-safety', true);
    document.getElementById('edit-sds-name').value = item.name || '';
    document.getElementById('edit-sds-status').innerHTML = '';
    document.getElementById('edit-sds-result').innerHTML = '';
    fetchItemSds(_editItemId).then(renderEditSds);
}

function renderEditSds(rows) {
    const el = document.getElementById('edit-sds-result');
    if (!el) return;
    el.innerHTML = (rows && rows.length)
        ? rows.map(sdsCardHtml).join('')
        : `<div class="text-muted small">${t('No SDS attached yet.')}</div>`;
}

// Look up safety data from PubChem and attach it to the current item (persists immediately).
async function lookupSds() {
    const name   = (document.getElementById('edit-sds-name').value || '').trim();
    const status = document.getElementById('edit-sds-status');
    const btn    = document.getElementById('edit-sds-lookup-btn');
    if (!name) { status.innerHTML = `<span class="text-danger">${t('Enter a chemical name first.')}</span>`; return; }
    btn.disabled = true;
    status.innerHTML = `<span class="text-muted"><span class="spinner-border spinner-border-sm me-1"></span>${t('Searching PubChem…')}</span>`;
    try {
        const res = await fetch(`/api/sds/lookup?itemId=${_editItemId}&name=${encodeURIComponent(name)}`);
        if (!res.ok) { status.innerHTML = `<span class="text-danger">${t('Lookup failed.')}</span>`; return; }
        const data = await res.json();
        if (!data.success) {
            let html = `<span class="text-warning">${esc(data.error || t('No data found.'))}</span>`;
            if (data.suggestions && data.suggestions.length) {
                html += `<div class="mt-1"><span class="text-muted">${t('Did you mean:')}</span> ` +
                    data.suggestions.map(s =>
                        `<button type="button" class="btn btn-sm btn-outline-secondary me-1 mb-1" data-name="${esc(s)}" onclick="sdsSuggest(this.dataset.name)">${esc(s)}</button>`
                    ).join('') + '</div>';
            } else {
                html += `<div class="text-muted small mt-1">${t('Try a chemical name (e.g. “sodium hypochlorite”) rather than a brand or product name.')}</div>`;
            }
            status.innerHTML = html;
            renderEditSds([]);
            return;
        }
        status.innerHTML = `<span class="text-success"><i class="bi bi-check-lg me-1"></i>${t('Safety data attached.')}</span>`;
        renderEditSds(data.sheets);
    } catch {
        status.innerHTML = `<span class="text-danger">${t('Network error.')}</span>`;
    } finally {
        btn.disabled = false;
    }
}

// Apply a PubChem suggestion and re-run the lookup with the exact chemical name.
function sdsSuggest(name) {
    document.getElementById('edit-sds-name').value = name;
    lookupSds();
}

// View modal: show the "View SDS Info" button only when this item has data attached.
function setupViewSds(itemId) {
    const block = document.getElementById('modal-sds-block');
    if (!block) return;
    _currentSdsRows = [];
    block.classList.add('d-none');
    setTabVisible('view-tab-safety', false);
    if (!(window.modules && window.modules.sds)) return;
    fetchItemSds(itemId).then(rows => {
        _currentSdsRows = rows || [];
        const has = _currentSdsRows.length > 0;
        block.classList.toggle('d-none', !has);
        setTabVisible('view-tab-safety', has);
        if (!has) return;
        const signal = (_currentSdsRows.find(r => r.signalWord) || {}).signalWord;
        window.applySignalBadge(document.getElementById('modal-sds-signal'), signal);
        const pics = _currentSdsRows.map(r => r.pictograms || '').filter(Boolean).join('; ');
        window.renderPictograms(document.getElementById('modal-sds-pictograms'), pics, 30);
    });
}

function viewSds() {
    const body = document.getElementById('sds-info-body');
    body.innerHTML = (_currentSdsRows && _currentSdsRows.length)
        ? _currentSdsRows.map(sdsCardHtml).join('')
        : `<div class="text-muted">${t('No safety data attached.')}</div>`;
    bootstrap.Modal.getOrCreateInstance(document.getElementById('sdsInfoModal')).show();
}

// ── Cost & Valuation module ───────────────────────────────────────────────────

function moduleCurrency() { return window.costCurrency || '$'; }

function fmtMoney(n) {
    if (n == null || isNaN(n)) return '-';
    return moduleCurrency() + Number(n).toLocaleString(APP_LOCALE, { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

function setupEditCost(item) {
    const section = document.getElementById('edit-cost-section');
    if (!section) return;
    if (!(window.modules && window.modules.cost)) { section.classList.add('d-none'); setTabVisible('edit-tab-cost', false); return; }
    section.classList.remove('d-none');
    setTabVisible('edit-tab-cost', true);
    document.getElementById('edit-cost-currency').textContent = moduleCurrency();
    document.getElementById('edit-cost-status').innerHTML = '';
    document.getElementById('edit-cost-unit').value = '';
    document.getElementById('edit-cost-purchase').value = '';
    document.getElementById('edit-cost-life').value = '';
    fetch(`/api/cost/item/${_editItemId}`).then(r => r.ok ? r.json() : null).then(c => {
        if (!c) return;
        document.getElementById('edit-cost-unit').value = c.unitCost ?? '';
        document.getElementById('edit-cost-purchase').value = c.purchaseDate || '';
        document.getElementById('edit-cost-life').value = c.usefulLifeMonths ?? '';
    }).catch(() => {});
}

async function saveCost() {
    const status = document.getElementById('edit-cost-status');
    const btn    = document.getElementById('edit-cost-save-btn');
    const unit   = parseFloat(document.getElementById('edit-cost-unit').value);
    if (isNaN(unit) || unit < 0) { status.innerHTML = `<span class="text-danger">${t('Enter a valid unit cost.')}</span>`; return; }
    const payload = {
        unitCost: unit,
        purchaseDate: document.getElementById('edit-cost-purchase').value || null,
        usefulLifeMonths: parseInt(document.getElementById('edit-cost-life').value) || null
    };
    btn.disabled = true;
    status.innerHTML = '';
    try {
        const res = await fetch(`/api/cost/item/${_editItemId}`, {
            method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload)
        });
        status.innerHTML = res.ok
            ? `<span class="text-success"><i class="bi bi-check-lg me-1"></i>${t('Saved.')}</span>`
            : `<span class="text-danger">${t('Save failed.')}</span>`;
    } catch {
        status.innerHTML = `<span class="text-danger">${t('Network error.')}</span>`;
    } finally {
        btn.disabled = false;
    }
}

// ── Convert item type ─────────────────────────────────────────────────────────

function handleConvertTypeClick() {
    const btn = document.getElementById('convert-type-btn');
    if (!btn) return;
    if (btn.dataset.armed !== '1') {
        btn.dataset.armed = '1';
        btn.classList.remove('btn-outline-secondary');
        btn.classList.add('btn-danger');
        btn.innerHTML = `<i class="bi bi-exclamation-triangle me-1"></i>${t('Confirm convert to {0}?', t(btn.dataset.targetType))}`;
        btn._resetTimer = setTimeout(() => {
            btn.dataset.armed = '';
            btn.classList.remove('btn-danger');
            btn.classList.add('btn-outline-secondary');
            btn.innerHTML = `<i class="bi bi-arrow-left-right me-1"></i>${t('Convert to {0}', t(btn.dataset.targetType))}`;
        }, 4000);
        return;
    }
    clearTimeout(btn._resetTimer);
    doConvertType();
}

async function doConvertType() {
    const btn = document.getElementById('convert-type-btn');
    if (btn) btn.disabled = true;
    const res = await apiPost('ConvertItemType', { id: _editItemId });
    if (res.success) {
        const editEl = document.getElementById('editItemModal');
        editEl.addEventListener('hidden.bs.modal', function onHidden() {
            editEl.removeEventListener('hidden.bs.modal', onHidden);
            openItemModal(_editItemId);
            _needsReload = true;
        });
        _editModal.hide();
    } else {
        showEditAlert(res.error || t('Conversion failed.'), 'danger');
        if (btn) {
            btn.disabled = false;
            btn.dataset.armed = '';
            btn.classList.remove('btn-danger');
            btn.classList.add('btn-outline-secondary');
            btn.innerHTML = `<i class="bi bi-arrow-left-right me-1"></i>${t('Convert to {0}', t(btn.dataset.targetType))}`;
        }
    }
}

function setupViewCost(s) {
    const block = document.getElementById('modal-cost-block');
    if (!block) return;
    block.classList.add('d-none');
    setTabVisible('view-tab-cost', false);
    if (!(window.modules && window.modules.cost)) return;
    fetch(`/api/cost/item/${s.id}`).then(r => r.ok ? r.json() : null).then(c => {
        if (!c || c.unitCost == null) return;
        document.getElementById('modal-cost-unit').textContent = fmtMoney(c.unitCost);
        document.getElementById('modal-cost-line').textContent = fmtMoney(c.unitCost * (s.quantity || 0));
        block.classList.remove('d-none');
        setTabVisible('view-tab-cost', true);
    }).catch(() => {});
}

// ── Maintenance module ─────────────────────────────────────────────────────────

// 'overdue' when the next-due date is in the past, 'due' when within 14 days, else null.
function maintenanceDueState(dateStr) {
    if (!dateStr) return null;
    const d = new Date(dateStr + 'T00:00:00');
    if (isNaN(d)) return null;
    const today = new Date(); today.setHours(0, 0, 0, 0);
    const days = Math.round((d - today) / 86400000);
    if (days < 0) return 'overdue';
    if (days <= 14) return 'due';
    return null;
}

function fmtMaintDate(dateStr) {
    if (!dateStr) return null;
    const d = new Date(dateStr + 'T00:00:00');
    if (isNaN(d)) return esc(dateStr);
    return d.toLocaleDateString(APP_LOCALE, { year: 'numeric', month: 'short', day: 'numeric' });
}

// Top-of-modal banner: out for maintenance, or due/overdue. Driven by the status fields.
function applyMaintenanceBanner(s) {
    const banner = document.getElementById('modal-maintenance-banner');
    const text   = document.getElementById('modal-maintenance-text');
    if (!banner) return;
    banner.classList.add('d-none');
    if (!(window.modules && window.modules.maintenance)) return;
    if (s.maintenanceOut) {
        banner.className = 'alert alert-info d-flex align-items-start gap-2 mb-3';
        text.innerHTML = `<strong>${t('Out for maintenance.')}</strong> ${t('This item is currently being serviced.')}`;
        banner.classList.remove('d-none');
        return;
    }
    const state = maintenanceDueState(s.nextMaintenanceDue);
    if (state === 'overdue') {
        banner.className = 'alert alert-danger d-flex align-items-start gap-2 mb-3';
        text.innerHTML = `<strong>${t('Maintenance overdue.')}</strong> ${t('Service was due {0}.', fmtMaintDate(s.nextMaintenanceDue))}`;
        banner.classList.remove('d-none');
    } else if (state === 'due') {
        banner.className = 'alert alert-warning d-flex align-items-start gap-2 mb-3';
        text.innerHTML = `<strong>${t('Maintenance due.')}</strong> ${t('Service is due {0}.', fmtMaintDate(s.nextMaintenanceDue))}`;
        banner.classList.remove('d-none');
    }
}

// View modal: maintenance tab (reusable items only) + the due/overdue banner.
function setupViewMaintenance(s) {
    setTabVisible('view-tab-maintenance', false);
    applyMaintenanceBanner(s);
    if (!(window.modules && window.modules.maintenance)) return;
    if (s.itemType !== 'Reusable') return;
    setTabVisible('view-tab-maintenance', true);
    document.getElementById('modal-maint-last').textContent = '-';
    document.getElementById('modal-maint-next').textContent = '-';
    document.getElementById('modal-maintenance-actions').innerHTML = '';
    fetch('/api/inventory/maintenance/status/' + s.id)
        .then(r => r.ok ? r.json() : null)
        .then(m => { if (m) renderViewMaintenance(s, m); })
        .catch(() => {});
}

function maintNextBadge(dateStr) {
    const state = maintenanceDueState(dateStr);
    const pretty = fmtMaintDate(dateStr);
    if (state === 'overdue') return `<span class="badge bg-danger">${t('Overdue')}</span> <span class="text-muted small">${pretty}</span>`;
    if (state === 'due')     return `<span class="badge bg-warning text-dark">${t('Due soon')}</span> <span class="text-muted small">${pretty}</span>`;
    return esc(pretty);
}

function renderViewMaintenance(s, m) {
    const canWrite = document.getElementById('view-pane-maintenance').dataset.canWrite === '1';
    const sched = m.schedule;
    const visit = m.openVisit;

    document.getElementById('modal-maint-last').textContent =
        sched && sched.lastMaintainedDate ? fmtMaintDate(sched.lastMaintainedDate) : t('Never');
    document.getElementById('modal-maint-next').innerHTML =
        sched && sched.nextDueDate ? maintNextBadge(sched.nextDueDate) : t('Not scheduled');

    const actions = document.getElementById('modal-maintenance-actions');
    if (visit) {
        const since  = window.fmtUtc(visit.outForMaintenanceAt, 'date');
        const out    = visit.vendorName ? t('Out for maintenance to <strong>{0}</strong>', esc(visit.vendorName)) : t('Out for maintenance');
        actions.innerHTML = `
            <div class="border rounded p-2 mb-2 d-flex justify-content-between align-items-center flex-wrap gap-2">
                <div><i class="bi bi-tools me-1"></i>${out}
                    <span class="badge bg-secondary ms-1">x${visit.quantity}</span>
                    <span class="text-muted small ms-2">${t('since {0}', since)}</span></div>
                ${canWrite ? `<button class="btn btn-sm btn-outline-success" onclick="handleMaintenanceReturn()">
                    <i class="bi bi-box-arrow-in-down me-1"></i>${t('Return from maintenance')}</button>` : ''}
            </div>`;
        return;
    }

    if (!canWrite) { actions.innerHTML = `<p class="text-muted small mb-0">${t('This item is not out for maintenance.')}</p>`; return; }
    if (s.availableQuantity <= 0) {
        actions.innerHTML = `<p class="text-muted small mb-0">${t('No units available to send out for maintenance.')}</p>`;
        return;
    }

    actions.innerHTML = `
        <h6 class="fw-semibold mb-2">${t('Send Out for Maintenance')}</h6>
        <div class="mb-2">
            <label class="form-label small mb-1">${t('Vendor')} <span class="text-muted">${t('(optional)')}</span></label>
            <div class="position-relative">
                <input type="text" id="maint-vendor-input" class="form-control form-control-sm" placeholder="${esc(t('Search vendors…'))}" oninput="onMaintVendorInput()" autocomplete="off" />
                <input type="hidden" id="maint-vendor-id" />
                <div id="maint-vendor-dd" class="d-none position-absolute w-100 border rounded bg-body shadow-sm"
                     style="top:100%;z-index:1060;max-height:180px;overflow-y:auto;font-size:.875rem"></div>
            </div>
        </div>
        <div class="row g-2 mb-1 align-items-end">
            <div class="col-3"><label class="form-label small mb-1">${t('Qty')}</label><input type="number" id="maint-qty" class="form-control form-control-sm" value="1" min="1" max="${s.availableQuantity}"></div>
            <div class="col"><label class="form-label small mb-1">${t('Notes')}</label><input type="text" id="maint-notes" class="form-control form-control-sm" placeholder="${esc(t('Optional'))}"></div>
            <div class="col-auto"><button class="btn btn-sm btn-primary" onclick="handleMaintenanceOut()"><i class="bi bi-tools me-1"></i>${t('Send Out')}</button></div>
        </div>`;
}

async function maintApiPost(path, body) {
    const res = await fetch('/api/inventory/maintenance/' + path, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        credentials: 'include',
        body: JSON.stringify(body)
    });
    if (!res.ok) {
        let text = (await res.text() || '').trim();
        if (!text || text.charAt(0) === '<') text = t('Something went wrong ({0}).', res.status);
        throw text;
    }
    return res;
}

window.handleMaintenanceOut = async function () {
    const vendorId = parseInt(document.getElementById('maint-vendor-id').value) || null;
    const qty      = parseInt(document.getElementById('maint-qty').value) || 1;
    const notes    = (document.getElementById('maint-notes').value || '').trim();
    try {
        await maintApiPost('out', { itemId: _currentItemId, quantity: qty, vendorId, notes });
        showAlert('modal-alert', t('Sent out for maintenance.'), 'success');
        _needsReload = true;
        await refreshModal();
    } catch (msg) { showAlert('modal-alert', msg || t('Action failed.'), 'danger'); }
};

window.handleMaintenanceReturn = async function () {
    try {
        await maintApiPost('return', { itemId: _currentItemId });
        showAlert('modal-alert', t('Returned from maintenance.'), 'success');
        _needsReload = true;
        await refreshModal();
    } catch (msg) { showAlert('modal-alert', msg || t('Action failed.'), 'danger'); }
};

// Vendor typeahead for the out-for-maintenance panel (mirrors the client typeahead).
var _maintVendorTimer = null;
window.onMaintVendorInput = function () {
    clearTimeout(_maintVendorTimer);
    document.getElementById('maint-vendor-id').value = '';
    const q = (document.getElementById('maint-vendor-input').value || '').trim();
    if (q.length < 1) { hideMaintVendorDd(); return; }
    _maintVendorTimer = setTimeout(function () {
        fetch('/api/vendors/search?q=' + encodeURIComponent(q), { credentials: 'include' })
            .then(r => r.json())
            .then(vendors => showMaintVendorDd(vendors, q))
            .catch(() => hideMaintVendorDd());
    }, 200);
};

function showMaintVendorDd(vendors, query) {
    const dd = document.getElementById('maint-vendor-dd');
    if (!dd) return;
    const escH = s => s == null ? '' : String(s).replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;').replace(/"/g,'&quot;');
    const rows = (vendors || []).map(v =>
        '<div class="px-2 py-1" style="cursor:pointer" ' +
        'onmousedown="selectMaintVendor(' + v.id + ',\'' + escH(v.name).replace(/'/g,"&#39;") + '\')" ' +
        'onmouseover="this.classList.add(\'bg-body-secondary\')" onmouseout="this.classList.remove(\'bg-body-secondary\')">' +
        escH(v.name) + (v.phone ? '<span class="text-muted ms-2">' + escH(v.phone) + '</span>' : '') + '</div>');
    rows.push('<div class="px-2 py-1 text-primary" style="cursor:pointer;border-top:1px solid var(--bs-border-color)" ' +
        'onmousedown="quickCreateMaintVendor(\'' + escH(query).replace(/'/g,"&#39;") + '\')" ' +
        'onmouseover="this.classList.add(\'bg-body-secondary\')" onmouseout="this.classList.remove(\'bg-body-secondary\')">' +
        '<i class="bi bi-plus-circle me-1"></i>' + t('Create "{0}"', escH(query)) + '</div>');
    dd.innerHTML = rows.join('');
    dd.classList.remove('d-none');
}

function hideMaintVendorDd() {
    const dd = document.getElementById('maint-vendor-dd');
    if (dd) dd.classList.add('d-none');
}

window.selectMaintVendor = function (id, name) {
    document.getElementById('maint-vendor-id').value = id;
    document.getElementById('maint-vendor-input').value = name;
    hideMaintVendorDd();
};

window.quickCreateMaintVendor = function (name) {
    hideMaintVendorDd();
    fetch('/api/vendors/quick-create', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        credentials: 'include',
        body: JSON.stringify({ name: name })
    })
    .then(r => r.json())
    .then(v => selectMaintVendor(v.id, v.name))
    .catch(() => {});
};

// Edit modal: maintenance schedule form (reusable items only).
function setupEditMaintenance(item) {
    const section = document.getElementById('edit-maintenance-section');
    if (!section) return;
    const on = window.modules && window.modules.maintenance && item.itemType === 'Reusable';
    setTabVisible('edit-tab-maintenance', !!on);
    if (!on) return;
    document.getElementById('edit-maint-last').value = '';
    document.getElementById('edit-maint-interval').value = '';
    document.getElementById('edit-maint-unit').value = '1';
    document.getElementById('edit-maint-notes').value = '';
    document.getElementById('edit-maint-next').textContent = '';
    document.getElementById('edit-maint-status').innerHTML = '';
    fetch('/api/inventory/maintenance/status/' + _editItemId)
        .then(r => r.ok ? r.json() : null)
        .then(m => {
            if (!m || !m.schedule) return;
            const sc = m.schedule;
            if (sc.lastMaintainedDate) document.getElementById('edit-maint-last').value = sc.lastMaintainedDate.substring(0, 10);
            document.getElementById('edit-maint-interval').value = sc.intervalValue || '';
            document.getElementById('edit-maint-unit').value = String(sc.intervalUnit ?? 1);
            document.getElementById('edit-maint-notes').value = sc.notes || '';
            updateEditMaintNext();
        })
        .catch(() => {});
}

function updateEditMaintNext() {
    const el = document.getElementById('edit-maint-next');
    if (!el) return;
    const last = document.getElementById('edit-maint-last').value;
    const val  = parseInt(document.getElementById('edit-maint-interval').value) || 0;
    const unit = document.getElementById('edit-maint-unit').value;
    if (!last || val <= 0) { el.textContent = ''; return; }
    const d = new Date(last + 'T00:00:00');
    if (isNaN(d)) { el.textContent = ''; return; }
    if (unit === '0') d.setDate(d.getDate() + val);
    else if (unit === '1') d.setMonth(d.getMonth() + val);
    else d.setFullYear(d.getFullYear() + val);
    el.textContent = t('Next due: {0}', d.toLocaleDateString(APP_LOCALE, { year: 'numeric', month: 'short', day: 'numeric' }));
}

async function saveMaintenance() {
    const status = document.getElementById('edit-maint-status');
    const btn    = document.getElementById('edit-maint-save-btn');
    const payload = {
        itemId: _editItemId,
        lastMaintainedDate: document.getElementById('edit-maint-last').value || null,
        intervalValue: parseInt(document.getElementById('edit-maint-interval').value) || 0,
        intervalUnit: parseInt(document.getElementById('edit-maint-unit').value) || 1,
        notes: document.getElementById('edit-maint-notes').value.trim() || null
    };
    btn.disabled = true;
    status.innerHTML = '';
    try {
        const res = await fetch('/api/inventory/maintenance/schedule', {
            method: 'POST', headers: { 'Content-Type': 'application/json' }, credentials: 'include', body: JSON.stringify(payload)
        });
        status.innerHTML = res.ok
            ? `<span class="text-success"><i class="bi bi-check-lg me-1"></i>${t('Saved.')}</span>`
            : `<span class="text-danger">${t('Save failed.')}</span>`;
        if (res.ok) { updateEditMaintNext(); _needsReload = true; }
    } catch {
        status.innerHTML = `<span class="text-danger">${t('Network error.')}</span>`;
    } finally {
        btn.disabled = false;
    }
}

// Job Numbers module: every job this item has been used on. Kits hold no history of their own.
let _jobHistory = [];

async function setupViewJobs(s) {
    setTabVisible('view-tab-jobs', false);
    if (!(window.modules && window.modules.jobs) || s.itemType === 'Kit') return;
    setTabVisible('view-tab-jobs', true);
    const filter = document.getElementById('jobs-filter');
    if (filter.dataset.itemId !== String(s.id)) {
        filter.value = '';
        filter.dataset.itemId = s.id;
    }
    _jobHistory = [];
    document.getElementById('jobs-summary').innerHTML = '';
    document.getElementById('jobs-list').innerHTML = `<p class="text-muted small">${t('Loading...')}</p>`;
    const res = await fetch('/api/jobs/item/' + s.id);
    if (s.id !== _currentItemId) return;
    if (!res.ok) {
        document.getElementById('jobs-list').innerHTML = `<p class="text-danger small">${t('Could not load job history.')}</p>`;
        return;
    }
    _jobHistory = await res.json();
    renderJobHistory();
}

window.filterJobHistory = function (jobNumber) {
    document.getElementById('jobs-filter').value = jobNumber;
    renderJobHistory();
};

window.renderJobHistory = function () {
    const query = document.getElementById('jobs-filter').value.trim().toLowerCase();
    const jobs = [...new Set(_jobHistory.map(e => e.jobNumber))];
    const summary = document.getElementById('jobs-summary');
    summary.innerHTML = jobs.map(j =>
        `<button type="button" class="btn btn-sm btn-outline-secondary" data-job="${esc(j)}">${esc(j)}</button>`).join('');
    summary.querySelectorAll('button').forEach(b => b.onclick = () => filterJobHistory(b.dataset.job));

    const rows = _jobHistory.filter(e => !query || `${e.jobNumber} ${e.who}`.toLowerCase().includes(query));
    document.getElementById('jobs-list').innerHTML = rows.length
        ? `<table class="table table-sm small mb-0">
            <thead><tr><th>${t('Job')}</th><th>${t('Date')}</th><th>${t('Who')}</th><th>${t('Action')}</th><th class="text-end">${t('Qty')}</th></tr></thead>
            <tbody>${rows.map(e => `<tr><td>${esc(e.jobNumber)}</td><td>${window.fmtUtc(e.at, 'date')}</td>
                <td>${esc(e.who)}</td><td>${esc(t(e.action))}</td><td class="text-end">${e.quantity}</td></tr>`).join('')}</tbody>
          </table>`
        : `<p class="text-muted small">${_jobHistory.length ? t('No matching entries.') : t('No job numbers recorded for this item yet.')}</p>`;
};

// Show/hide a nav-tab list item by id, used to gate module tabs (Safety, Cost)
// the same way their content sections are gated.
function setTabVisible(tabItemId, visible) {
    const el = document.getElementById(tabItemId);
    if (el) el.classList.toggle('d-none', !visible);
}

// Reset a tabbed modal to its first (General) tab so a reopened modal never
// lands on a tab that is now hidden.
function activateTab(btnId) {
    const btn = document.getElementById(btnId);
    if (btn && window.bootstrap && bootstrap.Tab) {
        bootstrap.Tab.getOrCreateInstance(btn).show();
    }
}
