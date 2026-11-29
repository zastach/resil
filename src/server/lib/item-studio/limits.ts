function integerSetting(name: string, fallback: number, maximum: number) {
  const value = Number(process.env[name]);
  return Number.isSafeInteger(value) && value >= 1 && value <= maximum ? value : fallback;
}
export const keyLimit = () => integerSetting('RESIL_ITEM_KEY_LIMIT', 10, 99999);
export const mediaLimitBytes = () => integerSetting('RESIL_ITEM_MEDIA_MIB', 64, 1024) * 1024 * 1024;
