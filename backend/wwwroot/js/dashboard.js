const dashboardMapElement = document.getElementById('dashboard-map');

if (dashboardMapElement) {
    const map = L.map(dashboardMapElement, { scrollWheelZoom: false }).setView([54.59, 55.38], 11);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
        attribution: '&copy; OpenStreetMap contributors', maxZoom: 19
    }).addTo(map);
    const layers = L.featureGroup().addTo(map);
    for (const element of document.querySelectorAll('#dashboard-fields > div')) {
        try {
            const layer = L.geoJSON(JSON.parse(element.dataset.geometry), {
                style: { color: '#52734d', weight: 2, fillOpacity: 0.3 }
            });
            const link = document.createElement('a');
            link.href = `/mvc/map?field=${encodeURIComponent(element.dataset.id)}`;
            link.textContent = element.dataset.name;
            layer.bindPopup(link);
            layer.addTo(layers);
        } catch (error) {
            console.error('Не удалось показать границы поля:', error);
        }
    }
    if (layers.getLayers().length) map.fitBounds(layers.getBounds(), { padding: [24, 24], maxZoom: 15 });
}
