export const QUEST_CLUES_CAPABILITY = 'quest-clues-v1';

export const clueFields = [
  { key: 'requiresClue', label: 'Requires clue' },
  { key: 'grantsClue', label: 'Records clue' },
  { key: 'hideWithClue', label: 'Hide after clue' },
] as const;

export type ChoiceClues = Partial<Record<(typeof clueFields)[number]['key'], string>>;

const isRecord = (raw: unknown): raw is Record<string, unknown> =>
  raw !== null && typeof raw === 'object' && !Array.isArray(raw);

export function validChoiceClues(choice: unknown): boolean {
  if (!isRecord(choice)) return false;
  for (const { key } of clueFields) {
    const value = choice[key];
    if (
      value != null &&
      value !== '' &&
      (typeof value !== 'string' ||
        !/^[a-z0-9][a-z0-9._-]{0,79}$/.test(value) ||
        /\s/.test(value) ||
        value.startsWith('quest-progress.'))
    )
      return false;
  }
  return !choice.requiresClue || choice.requiresClue !== choice.hideWithClue;
}

export function definitionUsesQuestClues(definition: unknown): boolean {
  return (
    isRecord(definition) &&
    Array.isArray(definition.dialogue) &&
    definition.dialogue.some(
      (node) =>
        isRecord(node) &&
        Array.isArray(node.choices) &&
        node.choices.some((choice) => isRecord(choice) && clueFields.some(({ key }) => Boolean(choice[key]))),
    )
  );
}

export function clueChoiceVisible(choice: ChoiceClues, known: ReadonlySet<string>): boolean {
  return (
    (!choice.requiresClue || known.has(choice.requiresClue)) &&
    (!choice.hideWithClue || !known.has(choice.hideWithClue))
  );
}
