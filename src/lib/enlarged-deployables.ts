export const minSpeakerScale = 1.01;
export const maxSpeakerScale = 6;

export function parseSpeakerScale(value: string): number | null {
  if (value !== value.trim() || !/^[0-9]{1,4}(?:\.[0-9]{1,2})?$/.test(value)) return null;
  const scale = Number(value);
  return scale >= minSpeakerScale && scale <= maxSpeakerScale ? scale : null;
}
