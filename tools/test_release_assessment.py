import unittest
from validate_release import observation_window


class SelectionWindowTests(unittest.TestCase):
    def test_preexisting_descendants_are_not_new_births(self):
        data = {'initialNextId': 10, 'births': 1, 'alive': 1, 'capacity': 128,
                'selection': {'from': 100, 'liveEntries': 1, 'maxLiveEntries': 2,
                              'cohorts': [{'presentAtStart': False, 'born': 1, 'mature': 0}]}}
        world = {'lifeRecords': [{'id': 3, 'mother': 1, 'bornAt': 50, 'children': 5},
                                 {'id': 10, 'mother': 3, 'bornAt': 101, 'children': 0}]}
        records, groups = observation_window(data, world)
        self.assertEqual([r['id'] for r in records], [10])
        self.assertEqual(sum(g['born'] for g in groups), 1)

    def test_retained_archive_does_not_limit_trial_totals(self):
        data = {'initialNextId': 10, 'births': 600, 'alive': 1, 'capacity': 128,
                'selection': {'from': 100, 'liveEntries': 1, 'maxLiveEntries': 128,
                              'cohorts': [{'presentAtStart': False, 'born': 600, 'mature': 550}]}}
        records, groups = observation_window(data, {'lifeRecords': [{'id': 609, 'mother': 20}]})
        self.assertEqual(len(records), 1)
        self.assertEqual(sum(g['mature'] for g in groups), 550)

    def test_duplicate_birth_accounting_is_rejected(self):
        data = {'births': 1, 'alive': 1, 'capacity': 128,
                'selection': {'liveEntries': 1, 'maxLiveEntries': 1,
                              'cohorts': [{'presentAtStart': False, 'born': 2}]}}
        with self.assertRaises(RuntimeError):
            observation_window(data, {})

    def test_old_player_uses_observation_time_boundary(self):
        records, _ = observation_window({'simulationSeconds': 100},
                                        {'time': 200, 'lifeRecords': [{'id': 2, 'mother': 1, 'bornAt': 50},
                                                                    {'id': 3, 'mother': 1, 'bornAt': 150}]})
        self.assertEqual([r['id'] for r in records], [3])


if __name__ == '__main__':
    unittest.main()
