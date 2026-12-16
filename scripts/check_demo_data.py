"""Проверяет набор учебных данных через работающий API."""
import json
import os
import urllib.request
from datetime import date

base = os.environ.get("AGRO_API", "http://localhost:5000/api")
username = os.environ["AGRO_TEST_USER"]
password = os.environ["AGRO_TEST_PASSWORD"]


def request(path, token=None, body=None):
    headers = {"Content-Type": "application/json"}
    if token:
        headers["Authorization"] = "Bearer " + token
    data = None if body is None else json.dumps(body).encode("utf-8")
    with urllib.request.urlopen(urllib.request.Request(base + path, data=data, headers=headers), timeout=30) as response:
        return json.load(response)


token = request("/auth/login", body={"username": username, "password": password})["token"]
request("/auth/me", token)
crops = request("/crops", token)
varieties = request("/varieties", token)
fields = request("/fields", token)
experiments = request("/experiments", token)
analytics = request("/analytics/yield", token)

assert len(crops) == 6 and len(varieties) == 19 and len(fields) == 12 and len(experiments) == 32
assert len({crop["id"] for crop in crops}) == 6
assert all(variety["cropId"] in {crop["id"] for crop in crops} for variety in varieties)
assert {item["status"] for item in experiments} == {"Planned", "InProgress", "Completed"}

observation_count = 0
completed_yields = []
for experiment in experiments:
    field = next(field for field in fields if field["id"] == experiment["fieldId"])
    assert 0 < experiment["sowingArea"] <= field["area"]
    assert experiment["varietyId"] in {variety["id"] for variety in varieties}
    sowing = date.fromisoformat(experiment["sowingDate"])
    assert date.fromisoformat(experiment["plannedEndDate"]) >= sowing
    observations = request(f'/experiments/{experiment["id"]}/observations', token)
    observation_count += len(observations)
    for observation in observations:
        assert date.fromisoformat(observation["observationDate"]) >= sowing
        assert observation["plantHeight"] >= 0 and 0 <= observation["soilMoisture"] <= 100
        assert observation["plantCondition"] in ("Хорошее", "Удовлетворительное", "Плохое")
    if experiment["status"] == "Completed":
        end = date.fromisoformat(experiment["endDate"])
        assert end >= sowing and all(date.fromisoformat(item["observationDate"]) <= end for item in observations)
        assert 0 < experiment["harvestedArea"] <= experiment["sowingArea"] and experiment["harvestWeight"] >= 0
        completed_yields.append(experiment["harvestWeight"] / experiment["harvestedArea"] / 100)
    elif experiment["status"] == "Planned":
        assert not observations

for field in fields:
    geometry = json.loads(field["geometry"])
    assert field["area"] > 0 and geometry["type"] == "Polygon"
    assert geometry["coordinates"][0][0] == geometry["coordinates"][0][-1]

assert observation_count == 112 and len(completed_yields) == analytics["count"] == 20
assert abs(analytics["average"] - sum(completed_yields) / len(completed_yields)) < 0.0001
print("Учётная запись работает. Проверены: 12 полей, 6 культур, 19 сортов, 32 опыта, 112 наблюдений, связи и расчёты.")
