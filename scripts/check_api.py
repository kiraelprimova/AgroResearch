"""Проверка сквозного сценария на работающем API с удалением созданных записей."""
import json
import os
import urllib.error
import urllib.request
import uuid

base = os.environ.get('AGRO_API', 'http://localhost:5000/api')
email = os.environ['AGRO_TEST_USER']
password = os.environ['AGRO_TEST_PASSWORD']
token = ''
created = []


def request(method, path, body=None, expected=200):
    data = None if body is None else json.dumps(body).encode('utf-8')
    headers = {'Content-Type': 'application/json'}
    if token:
        headers['Authorization'] = 'Bearer ' + token
    req = urllib.request.Request(base + path, data=data, method=method, headers=headers)
    try:
        with urllib.request.urlopen(req, timeout=20) as response:
            code, result = response.status, response.read()
    except urllib.error.HTTPError as error:
        code, result = error.code, error.read()
    if code != expected:
        raise AssertionError(f'{method} {path}: ожидался {expected}, получен {code}: {result.decode("utf-8", "replace")}')
    return json.loads(result) if result else None


def add(path, body):
    item = request('POST', path, body, 201)
    created.append(f'{path}/{item["id"]}')
    return item


try:
    request('GET', '/fields', expected=401)
    request('POST', '/auth/login', {'email': email, 'password': 'incorrect-password'}, 401)
    token = request('POST', '/auth/login', {'email': email, 'password': password})['token']
    admin = request('GET', '/auth/me')
    assert admin['role'] == 'Admin'
    if os.environ.get('AGRO_EMPLOYEE_EMAIL'):
        admin_token = token
        token = request('POST', '/auth/login', {
            'email': os.environ['AGRO_EMPLOYEE_EMAIL'], 'password': os.environ['AGRO_EMPLOYEE_PASSWORD']
        })['token']
        assert request('GET', '/auth/me')['role'] == 'Employee'
        for path in ['/crops', '/varieties']:
            request('GET', path)
            request('POST', path, {}, 403)
            request('PUT', path + '/0', {}, 403)
            request('DELETE', path + '/0', expected=403)
        token = admin_token
    tag = uuid.uuid4().hex[:10]
    crop = add('/crops', {'name': 'Проверка ' + tag})
    variety = add('/varieties', {'name': 'Сорт ' + tag, 'cropId': crop['id']})
    geometry = {'type':'Polygon', 'coordinates': [[[55.38,54.59],[55.382,54.59],[55.382,54.592],[55.38,54.592],[55.38,54.59]]]}
    field = add('/fields', {'name':'Поле '+tag, 'location':'Проверка', 'geometry':json.dumps(geometry)})
    assert field['area'] > 0
    experiment = add('/experiments', {'name':'Опыт '+tag, 'purpose':'Проверка', 'fieldId':field['id'], 'varietyId':variety['id'], 'sowingDate':'2025-05-01', 'sowingArea':0.1})
    eid = experiment['id']
    details = request('GET', f'/experiments/{eid}')
    assert details['authorName'] == admin['fullName'] and details['userId'] == admin['id']
    assert 'user' not in details and 'passwordHash' not in details
    request('DELETE', '/fields/'+str(field['id']), expected=409)
    request('PATCH', f'/experiments/{eid}/complete', {'endDate':'2025-09-01','harvestedArea':0.1,'harvestWeight':280}, 409)
    request('PATCH', f'/experiments/{eid}/start')
    observation = request('POST', f'/experiments/{eid}/observations', {'observationDate':'2025-06-01','plantHeight':20,'soilMoisture':50,'plantCondition':'Хорошее'}, 201)
    request('PUT', '/observations/'+str(observation['id']), {'observationDate':'2025-06-01','plantHeight':25,'soilMoisture':101,'plantCondition':'Хорошее'}, 400)
    request('PUT', '/observations/'+str(observation['id']), {'observationDate':'2025-06-01','plantHeight':25,'soilMoisture':55,'plantCondition':'Хорошее'})
    result = request('PATCH', f'/experiments/{eid}/complete', {'endDate':'2025-09-01','harvestedArea':0.1,'harvestWeight':280})
    assert result['yield'] == 28
    analytics = request('GET', f'/analytics/yield?year=2025&cropId={crop["id"]}&fieldId={field["id"]}')
    assert analytics['count'] == 1 and analytics['results'][0]['yield'] == 28
    request('DELETE', '/observations/'+str(observation['id']), expected=409)
    print('Проверены авторизация, поле, ограничения связей, жизненный цикл, наблюдение и аналитика.')
finally:
    for path in reversed(created):
        try:
            request('DELETE', path, expected=204)
        except Exception as error:
            print(f'Не удалось удалить тестовую запись {path}: {error}')
