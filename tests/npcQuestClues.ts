import assert from 'node:assert/strict';
import { test } from 'node:test';
import { clueChoiceVisible, definitionUsesQuestClues, validChoiceClues } from '../src/lib/npc-quest-clues';

test('accepts legacy responses and consistent lowercase clue IDs', () => {
  assert(validChoiceClues({ text: 'Continue' }));
  assert(validChoiceClues({ requiresClue: 'case.dispatch-ledger_1', grantsClue: 'case.next' }));
  assert(validChoiceClues({ requiresClue: '', grantsClue: null }));
});

test('rejects invalid input and a reply that both requires and hides on the same clue', () => {
  for (const id of [false, 0, [], {}, 'Upper', 'bad clue', 'valid\n', '_first', 'a'.repeat(81)])
    assert(!validChoiceClues({ requiresClue: id }));
  assert(!validChoiceClues({ requiresClue: 'case.ledger', hideWithClue: 'case.ledger' }));
});

test('identifies all clue-dependent definitions for version-compatible sync', () => {
  assert(!definitionUsesQuestClues({ dialogue: [{ choices: [{ text: 'Continue', requiresClue: '' }] }] }));
  for (const field of ['requiresClue', 'grantsClue', 'hideWithClue'])
    assert(definitionUsesQuestClues({ dialogue: [{ choices: [{ [field]: 'case.ledger' }] }] }));
});

test('clue state unlocks and hides only the appropriate preview replies', () => {
  const clues = new Set<string>();
  assert(clueChoiceVisible({ hideWithClue: 'case.ledger' }, clues));
  assert(!clueChoiceVisible({ requiresClue: 'case.ledger' }, clues));
  clues.add('case.ledger');
  assert(!clueChoiceVisible({ hideWithClue: 'case.ledger' }, clues));
  assert(clueChoiceVisible({ requiresClue: 'case.ledger' }, clues));
  assert(clueChoiceVisible({}, clues));
});
