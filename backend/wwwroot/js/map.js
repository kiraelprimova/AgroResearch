const map = L.map('field-map').setView([54.59, 55.38], 12);
map.attributionControl.addAttribution('Данные полей: &copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap contributors</a>');
const streets = L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
    attribution: '&copy; OpenStreetMap contributors', maxZoom: 19
});
const satellite = L.tileLayer('https://tiles.maps.eox.at/wmts/1.0.0/s2cloudless-2024_3857/default/GoogleMapsCompatible/{z}/{y}/{x}.jpg', {
    attribution: 'EOxCloudless, EOX IT Services GmbH, Copernicus Sentinel data 2024, CC BY-NC-SA 4.0',
    maxNativeZoom: 14, maxZoom: 19
});
streets.addTo(map);
satellite.on('tileerror', () => {
    if (map.hasLayer(satellite)) { map.removeLayer(satellite); streets.addTo(map); }
});
const baseLayers = { 'Спутник': satellite, 'Карта': streets };
const esriKey = document.getElementById('field-map').dataset.esriKey;
if (esriKey) {
    const esri = L.esri.tiledMapLayer({
        url: 'https://ibasemaps-api.arcgis.com/arcgis/rest/services/World_Imagery/MapServer',
        token: esriKey, maxZoom: 19
    });
    esri.on('tileerror', () => {
        if (map.hasLayer(esri)) { map.removeLayer(esri); streets.addTo(map); }
    });
    baseLayers['Спутник Esri'] = esri;
}
L.control.layers(baseLayers).addTo(map);

const fields = [...document.querySelectorAll('#field-data > div')].map(element => ({ ...element.dataset }));
const fieldLayers = L.featureGroup().addTo(map);
const form = document.getElementById('field-form');
const selectedPanel = document.getElementById('selected-field');
const message = document.getElementById('map-message');
let selected = null;
let draftLayer = null;

function showField(field, layer) {
    if (!form.hidden || !message.hidden) return;
    selected = field;
    document.getElementById('selected-name').textContent = field.name;
    document.getElementById('selected-info').textContent = `${field.location}, ${Number(field.area).toFixed(2)} га. ${field.soilType || 'Тип почвы не указан'}`;
    document.getElementById('selected-description').textContent = field.description;
    document.getElementById('field-details').href = `/mvc/fields/${encodeURIComponent(field.id)}?returnUrl=${encodeURIComponent("/mvc/map?field=" + field.id)}`;
    selectedPanel.hidden = false;
    map.fitBounds(layer.getBounds(), { padding: [40, 40], maxZoom: 16 });
}

for (const field of fields) {
    try {
        const layer = L.geoJSON(JSON.parse(field.geometry), { style: { color: '#52734d', weight: 2, fillOpacity: 0.25 } });
        field.layer = layer;
        layer.on('click', () => showField(field, layer));
        layer.addTo(fieldLayers);
        if (new URLSearchParams(location.search).get('field') === field.id) showField(field, layer);
    } catch (error) {
        console.error('Не удалось показать поле', field.id, error);
    }
}

function updateGeometry() {
    const geometry = draftLayer.toGeoJSON().geometry;
    form.elements.geometry.value = JSON.stringify(geometry);
    document.getElementById('field-area').textContent = (turf.area(geometry) / 10000).toFixed(2);
}

function cancel() {
    map.pm.disableDraw();
    if (draftLayer) { draftLayer.pm.disable(); draftLayer.remove(); draftLayer = null; }
    if (selected && selected.layer && !fieldLayers.hasLayer(selected.layer)) selected.layer.addTo(fieldLayers);
    form.reset();
    form.hidden = true;
    message.hidden = true;
    selectedPanel.hidden = true;
}

function beginDrawing() {
    cancel();
    selected = null;
    message.hidden = false;
    map.pm.enableDraw('Polygon', { snappable: true, allowSelfIntersection: false });
}

map.on('pm:create', event => {
    draftLayer = event.layer;
    draftLayer.pm.enable({ allowSelfIntersection: false });
    draftLayer.on('pm:edit', updateGeometry);
    draftLayer.on('pm:markerdragend', updateGeometry);
    message.hidden = true;
    form.hidden = false;
    document.getElementById('form-title').textContent = 'Новое поле';
    updateGeometry();
});

document.getElementById('draw').addEventListener('click', beginDrawing);
document.getElementById('cancel-draw').addEventListener('click', cancel);
document.getElementById('cancel-edit').addEventListener('click', cancel);
form.addEventListener('submit', () => {
    if (draftLayer) updateGeometry();
});
document.getElementById('show-all').addEventListener('click', () => {
    if (fieldLayers.getLayers().length) map.fitBounds(fieldLayers.getBounds(), { padding: [40, 40] });
});
document.getElementById('edit-field').addEventListener('click', () => {
    form.reset();
    form.elements.id.value = selected.id;
    form.elements.name.value = selected.name;
    form.elements.location.value = selected.location;
    form.elements.soilType.value = selected.soilType;
    form.elements.description.value = selected.description;
    fieldLayers.removeLayer(selected.layer);
    draftLayer = L.geoJSON(JSON.parse(selected.geometry)).getLayers()[0].addTo(map);
    draftLayer.pm.enable({ allowSelfIntersection: false });
    draftLayer.on('pm:edit', updateGeometry);
    draftLayer.on('pm:markerdragend', updateGeometry);
    selectedPanel.hidden = true;
    form.hidden = false;
    document.getElementById('form-title').textContent = 'Редактирование поля';
    updateGeometry();
});

if (new URLSearchParams(location.search).get('draw') === '1') beginDrawing();
