"""Replace only the initial generated field contours and generated descriptions."""
import datetime
import json
import math
import pathlib
import subprocess

ROOT = pathlib.Path(__file__).resolve().parent.parent
FIELDS = ['Северное', 'Берёзовое', 'Луговое', 'Заречное', 'Восточное', 'Степное',
          'Рябиновое', 'Долинное', 'Южное', 'Полевое', 'Приозёрное', 'Западное']
OLD_FIELD = 'Модельный участок: название, почва и границы вымышлены, владение не устанавливают.'
OLD_EXP = 'Модельный опыт: даты и показатели вымышлены, публикацию исследования не воспроизводят.'
MYSQL = 'exec mysql --default-character-set=utf8mb4 -u"$MYSQL_USER" -p"$MYSQL_PASSWORD" "$MYSQL_DATABASE" --batch --skip-column-names'
def run(command, data=None):
    return subprocess.run(['docker', 'compose', 'exec', '-T', 'mysql', 'sh', '-c', command],
                          cwd=ROOT, input=data, capture_output=True, check=True).stdout
def query(sql): return run(MYSQL, sql.encode()).decode('utf-8').splitlines()
def literal(value): return 'CONVERT(0x' + value.encode('utf-8').hex() + ' USING utf8mb4)'
def area(points):
    s = sum((b[0]-a[0])*math.pi/180*(2+math.sin(a[1]*math.pi/180)+math.sin(b[1]*math.pi/180)) for a,b in zip(points,points[1:]))
    return round(abs(s)*6371008.8**2/2/10000, 4)

rows = [r.split('\t') for r in query('SELECT Id,Name,Description,Geometry FROM Fields ORDER BY Id;')]
features = json.loads((ROOT/'backend/wwwroot/data/farmland.geojson').read_text(encoding='utf-8'))['features']
if len(rows) != 12 or len(features) != 12 or [r[1] for r in rows] != FIELDS or any(r[2] != OLD_FIELD for r in rows):
    raise SystemExit('Поля изменены пользователем: автоматическая замена отменена.')
for index, row in enumerate(rows):
    lon, lat = 55.30 + index % 4 * .018, 54.55 + index // 4 * .012
    expected = [[lon,lat],[lon+.005,lat],[lon+.005,lat+.003],[lon,lat+.003],[lon,lat]]
    actual = json.loads(row[3])['coordinates'][0]
    if len(actual)!=5 or any(abs(a-b)>1e-8 for p,q in zip(actual,expected) for a,b in zip(p,q)):
        raise SystemExit('Границы поля изменены: автоматическая замена отменена.')
    largest = float(query(f'SELECT COALESCE(MAX(SowingArea),0) FROM Experiments WHERE FieldId={int(row[0])};')[0])
    if area(features[index]['geometry']['coordinates'][0]) < largest:
        raise SystemExit('Площадь нового контура меньше связанного опыта.')

backup_dir=ROOT/'backups'; backup_dir.mkdir(exist_ok=True)
backup=backup_dir/('before-field-contours-'+datetime.datetime.now().strftime('%Y%m%d-%H%M%S')+'.sql')
dump=run('exec mysqldump --default-character-set=utf8mb4 --single-transaction -u"$MYSQL_USER" -p"$MYSQL_PASSWORD" "$MYSQL_DATABASE" Fields Crops Varieties Experiments Observations')
if not dump or b'CREATE TABLE' not in dump: raise SystemExit('Резервная копия не создана.')
backup.write_bytes(dump)
statements=['START TRANSACTION']
for row, feature in zip(rows,features):
    geometry=json.dumps(feature['geometry'],separators=(',',':'))
    statements.append(f'UPDATE Fields SET Geometry={literal(geometry)}, Area={area(feature["geometry"]["coordinates"][0]):.4f}, Description={literal("Участок используется для размещения полевых опытов и наблюдения за посевами.")} WHERE Id={int(row[0])}')
statements.append('UPDATE Experiments SET Description='+literal('Сравнение развития растений и показателей урожайности в течение сезона.')+' WHERE Description='+literal(OLD_EXP))
statements.append('UPDATE Experiments SET Conclusion='+literal('Урожайность определена по массе собранного урожая и площади уборки.')+' WHERE Conclusion='+literal('Модельная оценка урожайности по итогам сезона.'))
statements.append('UPDATE Observations SET Notes='+literal('Осмотр посевов и оценка состояния растений.')+' WHERE Notes='+literal('Модельная запись наблюдения.'))
statements.append('COMMIT')
run(MYSQL, ('SET NAMES utf8mb4;\n'+';\n'.join(statements)+';').encode('utf-8'))
print('Контуры и описания обновлены. Резервная копия:',backup)
