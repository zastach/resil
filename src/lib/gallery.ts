import { rustSignGroups } from './rust-sign-sizes';
export const categories = [
  'Shop Signs',
  'Neon Signs',
  'Roleplay',
  'Clans & Teams',
  'Industrial',
  'Decorations',
  'Memes',
  'Events & Puzzles',
  'Server Resources',
  'Other',
] as const;
export const signs = rustSignGroups.flatMap((g) => g.sizes.map(([name, w, h]) => ({ name, w, h })));
export const ratio = (w: number, h: number) => {
  let a = w,
    b = h;
  while (b) [a, b] = [b, a % b];
  return w / a + ':' + h / a;
};
export type Album = {
  id: string;
  name: string;
  visibility: 'Personal' | 'Unlisted' | 'Public';
  category: string;
  reuse: boolean;
  cover: string | null;
};
export type Photo = {
  type: string;
  size: number;
  id: string;
  name: string;
  title: string;
  creator: string;
  folder: string | null;
  album: string | null;
  category: string | null;
  variant: string | null;
  reuse: boolean;
  stars: number;
  starred: boolean;
  hidden: boolean;
  reports: string[] | null;
  tags: string[];
  count: number;
};
export type GalleryResult = { items: Photo[]; more: boolean; admin: boolean };
