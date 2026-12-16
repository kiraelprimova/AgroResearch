"""One-time replacement of the original generated dataset. Does not touch users."""
import datetime
import json
import math
import pathlib
import subprocess

ROOT = pathlib.Path(__file__).resolve().parent.parent
SOURCES = json.loads((ROOT / 'scripts/variety_sources.json').read_text(encoding='utf-8'))
FIELDS = ['Северное', 'Берёзовое', 'Луговое', 'Заречное', 'Восточное', 'Степное',
          'Рябиновое', 'Долинное', 'Южное', 'Полевое', 'Приозёрное', 'Западное']
CROPS = ['Горох', 'Пшеница', 'Рожь', 'Ячмень', 'Овёс', 'Гречиха']
DESCRIPTIONS = ['Зернобобовая культура.', 'Зерновая культура, в подборке представлены яровые сорта.',
                'Зерновая культура, в подборке представлены озимые сорта.',
                'Зерновая культура, в подборке представлены яровые сорта.',
                'Зерновая культура, в подборке представлены яровые сорта.', 'Крупяная культура.']

def run(command, data=None):
    result = subprocess.run(['docker', 'compose', 'exec', '-T', 'mysql', 'sh', '-c', command],
                            cwd=ROOT, input=data, capture_output=True, check=True)
    return result.stdout

MYSQL = 'exec mysql --default-character-set=utf8mb4 -u"$MYSQL_USER" -p"$MYSQL_PASSWORD" "$MYSQL_DATABASE" --batch --skip-column-names'
def query(sql):
    return run(MYSQL, sql.encode('utf-8')).decode('utf-8').splitlines()

def literal(value):
    return "CONVERT(0x" + value.encode('utf-8').hex() + " USING utf8mb4)"

# Abort on any change to the original records instead of overwriting user work.
field_rows = [line.split('\t') for line in query('SELECT Id, Name, Description FROM Fields ORDER BY Id;')]
crop_rows = [line.split('\t') for line in query('SELECT Id, Name FROM Crops ORDER BY Id;')]
variety_rows = [line.split('\t') for line in query('SELECT v.Id, c.Name, v.Name FROM Varieties v JOIN Crops c ON c.Id=v.CropId ORDER BY v.Id;')]
experiment_rows = [line.split('\t') for line in query('SELECT Id, Name, Description FROM Experiments ORDER BY Id;')]
observation_count = query("SELECT COUNT(*) FROM Observations;")[0]
original_obs = query("SELECT COUNT(*) FROM Observations WHERE Notes=" + literal('Условное наблюдение для проверки журнала.') + ';')[0]
original_fields = query('SELECT COUNT(*) FROM Fields WHERE Location=' + literal('Чишминский район, условный участок') + ';')[0]
original_purposes = query('SELECT COUNT(*) FROM Experiments WHERE Purpose=' + literal('Учебный учёт роста растений и сравнение урожайности.') + ';')[0]
original_conclusions = query('SELECT COUNT(*) FROM Experiments WHERE (Status=' + literal('Completed') + ' AND Conclusion=' + literal('Условный результат для проверки учёта и аналитики.') + ') OR (Status<>' + literal('Completed') + ' AND Conclusion IS NULL);')[0]
original_varieties = query('SELECT COUNT(*) FROM Varieties WHERE Description IN (' + literal('Данные опытов учебные.') + ',' + literal('Условное название сорта для демонстрации приложения.') + ');')[0]
original_crops = query('SELECT COUNT(*) FROM Crops WHERE Description IN (' + ','.join(literal(s) for s in ['Учебные записи зернобобовой культуры.', 'Учебные записи зерновой культуры.', 'Учебные записи крупяной культуры.']) + ');')[0]
dates = query('SELECT SowingDate FROM Experiments ORDER BY Id;')
expected_dates = [f'{(2022 + i % 5 if i < 20 else 2026 if i < 28 else 2027):04}-05-{5 + i % 10:02}' for i in range(32)]
if ([r[1] for r in field_rows] != [f'Учебное поле {i:02}' for i in range(1, 13)] or
    any(r[2] != 'Демонстрационное поле; границы условные и не обозначают владения института.' for r in field_rows) or
    [r[1] for r in crop_rows] != CROPS or
    [r[1] for r in experiment_rows] != [f'Учебный опыт {i:02}' for i in range(1, 33)] or
    any(r[2] != 'Все показатели вымышлены и не являются результатами научного исследования.' for r in experiment_rows) or
    observation_count != '112' or original_obs != '112' or original_fields != '12' or
    original_purposes != '32' or original_conclusions != '32' or original_varieties != '19' or original_crops != '6' or dates != expected_dates):
    raise SystemExit('Данные отличаются от исходного набора: автоматическая замена отменена.')
old_names = ['Чишминский 95', 'Чишминский 229', 'Памяти Хангильдина', 'Памяти Попова']
expected = [('Горох', n) for n in old_names] + [(crop, f'Учебный сорт {i}') for crop in CROPS[1:] for i in range(1, 4)]
if [(r[1], r[2]) for r in variety_rows] != expected:
    raise SystemExit('Справочник сортов изменён: автоматическая замена отменена.')

backup_dir = ROOT / 'backups'
backup_dir.mkdir(exist_ok=True)
backup = backup_dir / ('before-model-data-' + datetime.datetime.now().strftime('%Y%m%d-%H%M%S') + '.sql')
dump = run('exec mysqldump --default-character-set=utf8mb4 --single-transaction -u"$MYSQL_USER" -p"$MYSQL_PASSWORD" "$MYSQL_DATABASE" Fields Crops Varieties Experiments Observations')
if not dump or b'CREATE TABLE' not in dump:
    raise SystemExit('Резервная копия не создана; замена отменена.')
backup.write_bytes(dump)

statements = ['START TRANSACTION']
for (id_, name), description in zip(crop_rows, DESCRIPTIONS):
    statements.append(f'UPDATE Crops SET Description={literal(description)} WHERE Id={int(id_)}')
positions = {name: 0 for name in CROPS}
for id_, crop, _ in variety_rows:
    source = SOURCES[crop]
    name = source['names'][positions[crop]]
    positions[crop] += 1
    description = 'Название сорта по открытому источнику: ' + source['source']
    if source.get('additional_source'):
        description += ' ; ' + source['additional_source']
    statements.append(f'UPDATE Varieties SET Name={literal(name)}, Description={literal(description)} WHERE Id={int(id_)}')
for (id_, _, _), name in zip(field_rows, FIELDS):
    statements.append(f'UPDATE Fields SET Name={literal(name)}, Location={literal("Республика Башкортостан, Чишминский район")}, Description={literal("Участок используется для размещения полевых опытов и наблюдения за посевами.")} WHERE Id={int(id_)}')
features = json.loads((ROOT / 'backend/wwwroot/data/farmland.geojson').read_text(encoding='utf-8'))['features']
if len(features) != len(field_rows):
    raise SystemExit('Неверное количество контуров полей.')
for (id_, _, _), feature in zip(field_rows, features):
    points = feature['geometry']['coordinates'][0]
    total = sum((b[0]-a[0])*math.pi/180*(2+math.sin(a[1]*math.pi/180)+math.sin(b[1]*math.pi/180)) for a,b in zip(points,points[1:]))
    field_area = round(abs(total)*6371008.8**2/2/10000, 4)
    max_area = float(query(f'SELECT COALESCE(MAX(SowingArea),0) FROM Experiments WHERE FieldId={int(id_)};')[0])
    if field_area < max_area: raise SystemExit('Площадь нового контура меньше связанного опыта.')
    geometry = json.dumps(feature['geometry'], separators=(',', ':'))
    statements.append(f'UPDATE Fields SET Geometry={literal(geometry)}, Area={field_area:.4f} WHERE Id={int(id_)}')
statements.append(f'''UPDATE Experiments e JOIN Fields f ON f.Id=e.FieldId JOIN Varieties v ON v.Id=e.VarietyId JOIN Crops c ON c.Id=v.CropId
    SET e.Name=CONCAT(c.Name, ' · ', v.Name, ' · ', f.Name, ' · ', YEAR(e.SowingDate)),
        e.Purpose={literal('Оценка развития посевов и урожайности сорта в полевых условиях.')},
        e.Description={literal('Сравнение развития растений и показателей урожайности в течение сезона.')},
        e.Conclusion=IF(e.Status='Completed', {literal('Урожайность определена по массе собранного урожая и площади уборки.')}, NULL),
        e.SowingDate=IF(c.Name={literal('Рожь')}, DATE_SUB(DATE_ADD(e.SowingDate, INTERVAL 4 MONTH), INTERVAL 1 YEAR), e.SowingDate)''')
statements.append('UPDATE Observations SET Notes=' + literal('Осмотр посевов и оценка состояния растений.'))
statements.append('COMMIT')
run(MYSQL, ('SET NAMES utf8mb4;\n' + ';\n'.join(statements) + ';\n').encode('utf-8'))
print(f'Обновлены 12 полей, 6 культур, 19 сортов, 32 опыта и 112 наблюдений. Копия: {backup}')
