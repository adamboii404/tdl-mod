"""Small deterministic tests for Survival Farming growth rules."""

GROW_HOURS = 48.0
WATER_HOURS = 24.0


class Plot:
    def __init__(self, growth=0.0, watered_at=-1.0, last_update=0.0):
        self.growth = growth
        self.watered_at = watered_at
        self.last_update = last_update


def advance(plot, now):
    if now < plot.last_update:
        plot.last_update = now
        return
    if plot.watered_at >= 0:
        end = min(now, plot.watered_at + WATER_HOURS)
        plot.growth = min(GROW_HOURS, plot.growth + max(0.0, end - plot.last_update))
    plot.last_update = now


def test_unwatered_crop_does_not_grow():
    plot = Plot(last_update=0.0)
    advance(plot, 48.0)
    assert plot.growth == 0.0


def test_one_watering_supports_only_24_hours():
    plot = Plot(watered_at=0.0, last_update=0.0)
    advance(plot, 24.0)
    advance(plot, 48.0)
    assert plot.growth == 24.0


def test_daily_watering_completes_crop_in_48_hours():
    plot = Plot(watered_at=0.0, last_update=0.0)
    advance(plot, 24.0)
    plot.watered_at = 24.0
    advance(plot, 48.0)
    assert plot.growth == GROW_HOURS


def test_missed_watering_time_is_not_retroactively_granted():
    plot = Plot(watered_at=0.0, last_update=0.0)
    advance(plot, 30.0)
    plot.watered_at = 30.0
    advance(plot, 42.0)
    assert plot.growth == 36.0


if __name__ == "__main__":
    tests = [
        test_unwatered_crop_does_not_grow,
        test_one_watering_supports_only_24_hours,
        test_daily_watering_completes_crop_in_48_hours,
        test_missed_watering_time_is_not_retroactively_granted,
    ]
    for test in tests:
        test()
    print(f"{len(tests)} growth and watering tests passed.")
