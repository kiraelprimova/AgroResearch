const harvestArea = document.querySelector('[name="harvestedArea"]');
const harvestWeight = document.querySelector('[name="harvestWeight"]');
const yieldPreview = document.getElementById('yield-preview');

function updateYield() {
    const area = Number(harvestArea.value);
    const weight = Number(harvestWeight.value);
    yieldPreview.textContent = area > 0 && harvestWeight.value !== '' ? (weight / area / 100).toFixed(2) : '-';
}

if (harvestArea && harvestWeight && yieldPreview) {
    harvestArea.addEventListener('input', updateYield);
    harvestWeight.addEventListener('input', updateYield);
}

for (const form of document.querySelectorAll('form[data-confirm]')) {
    form.addEventListener('submit', event => {
        if (!window.confirm(form.dataset.confirm)) event.preventDefault();
    });
}

for (const button of document.querySelectorAll('[data-chart-target]')) {
    button.addEventListener('click', () => {
        for (const option of document.querySelectorAll('[data-chart-target]')) {
            const selected = option === button;
            option.classList.toggle('selected', selected);
            option.setAttribute('aria-pressed', String(selected));
            document.getElementById(option.dataset.chartTarget).hidden = !selected;
        }
    });
}

function positionRowMenu(menu) {
    const panel = menu.querySelector('.row-menu-content');
    const anchor = menu.querySelector('summary').getBoundingClientRect();
    panel.style.position = 'fixed';
    panel.style.left = `${Math.max(8, Math.min(anchor.right - panel.offsetWidth, window.innerWidth - panel.offsetWidth - 8))}px`;
    panel.style.top = `${Math.max(8, Math.min(anchor.bottom + 3, window.innerHeight - panel.offsetHeight - 8))}px`;
    panel.style.right = 'auto';
}

for (const menu of document.querySelectorAll('.row-menu')) {
    menu.addEventListener('toggle', () => {
        if (!menu.open) return;
        for (const other of document.querySelectorAll('.row-menu[open]')) {
            if (other !== menu) other.open = false;
        }
        positionRowMenu(menu);
    });
}
window.addEventListener('scroll', () => {
    for (const menu of document.querySelectorAll('.row-menu[open]')) positionRowMenu(menu);
}, true);
window.addEventListener('resize', () => {
    for (const menu of document.querySelectorAll('.row-menu[open]')) positionRowMenu(menu);
});
