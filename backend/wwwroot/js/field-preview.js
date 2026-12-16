const preview = document.getElementById('field-preview');

try {
    const map = L.map(preview);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
        attribution: '&copy; OpenStreetMap contributors', maxZoom: 19
    }).addTo(map);
    const field = L.geoJSON(JSON.parse(preview.dataset.geometry), { style: { color: '#52734d' } }).addTo(map);
    map.fitBounds(field.getBounds(), { padding: [25, 25], maxZoom: 16 });
} catch (error) {
    preview.textContent = 'Не удалось отобразить границы поля.';
    console.error(error);
}
