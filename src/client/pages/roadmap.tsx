import ResilBrand from '@/components/ResilBrand';
import { IconCurrency, IconFlag, IconPhoto, IconShield, IconSwords, IconUsers } from '@tabler/icons-react';
import { Link } from 'react-router-dom';
import styles from './roadmap.module.css';

const stages = [
  {
    title: 'Available now',
    entries: [
      {
        title: '/sil Image Hosting',
        icon: IconPhoto,
        summary: 'Get your images ready for Rust signs.',
        detail:
          'Choose Image or Rust sign in Upload. Organize images in folders, publish selected folders to Explore and save community favorites. Existing shared folders stay unlisted.',
        link: { to: '/auth/image-guide', label: 'View sign dimensions' },
      },
      {
        title: 'NPC Studio',
        icon: IconUsers,
        summary: 'Custom characters for the RE world.',
        detail:
          'Staff can create NPCs with custom clothing, branching conversations, dialogue logic, and voice audio.',
      },
      {
        title: 'Map Hosting',
        icon: IconFlag,
        summary: 'Staff can host versioned Rust maps for event development.',
        detail:
          'Dedicated map uploads provide stable direct download links for Rust servers, separate from /sil image hosting.',
      },
    ],
  },
  {
    title: 'In development',
    entries: [
      {
        title: 'Item Studio',
        icon: IconFlag,
        summary: 'Create custom roleplay items using existing Rust items.',
        detail:
          'Our current development priority is finishing Item Studio before completing the community raid systems.',
      },
      {
        title: 'Community Raid Bases',
        icon: IconShield,
        summary: 'Build a base the whole server can raid. Next development priority.',
        detail:
          'Submit your build for feedback and a difficulty rating. The Raid Bases Panel can approve bases into rotation and vote on tier loot tables without staff approval. Players can also choose to risk their raid rewards for RP before starting.',
      },
      {
        title: 'Wagered Raids',
        icon: IconSwords,
        summary: 'Raid or defend without putting your own base at risk.',
        detail:
          'Pick an event base and agree on sides, resource stakes, and a time limit in RESil. Staff collect the stakes and start the event. After both sides get prep time, raiders win by destroying the TC before time runs out. Defenders win by keeping it intact.',
      },
      {
        title: '/siege',
        icon: IconFlag,
        summary: 'Sign up with your clan to raid a giant base together.',
        detail:
          'Multiple clans sign up for one massive raid in a large PvP zone. Clans work together to crack the base. Solo players can sign up as grubs and try to steal the loot.',
      },
    ],
  },
  {
    title: 'On the roadmap',
    entries: [
      {
        title: 'RE Subtitles',
        icon: IconFlag,
        summary: 'Read English subtitles while listening to in-game recordings.',
        detail:
          'We plan to explore optional, synchronized subtitles for prerecorded audio and vanilla cassette tapes, including foreign-language recordings, without changing how audio playback feels in Rust.',
      },
      {
        title: 'Player-Created NPCs',
        icon: IconUsers,
        summary: 'Bring your own characters into the world.',
        detail:
          'Build an NPC on RESil and submit it for approval and placement by staff. We’re exploring an NPC Panel that could review and place approved NPCs within tested limits.',
      },
      {
        title: 'Progress Across Wipes',
        icon: IconCurrency,
        summary: 'Earn access by playing across wipes.',
        detail:
          'We’re exploring more ways to exchange loot for RP, then trade RP for persistent experience. Experience and Discord roles could unlock access to community panels and more RESil tools.',
      },
      {
        title: 'RP Exceptions',
        icon: IconFlag,
        summary: 'Explore more options for player builds.',
        detail:
          'We’re exploring whether a Community Panel could handle requests like oversized items and deployables through RESil.',
      },
    ],
  },
  {
    title: 'Shelved concepts',
    entries: [
      {
        title: 'RE Archive & Time Machine',
        icon: IconFlag,
        summary: 'Preserve and revisit player creations from past wipes.',
        detail:
          'A future concept for saving bases to RESil, restoring them on the creative server with a code, and exploring historical builds on their original archived maps through on-demand server instances. Shelved with no committed development timeline.',
      },
      {
        title: '3D Building & Electrical Studio',
        icon: IconFlag,
        summary: 'Design and simulate vanilla Rust buildings and circuits.',
        detail:
          'A future concept for a browser-based building and electrical simulator with reusable, importable circuit modules. Shelved with no committed development timeline.',
      },
    ],
  },
];

export function Component() {
  return (
    <main className={styles.page}>
      <title>Community Roadmap | Rust Empires</title>
      <header className={styles.header}>
        <Link to='/auth/login'>
          <ResilBrand />
        </Link>
      </header>
      <div className={styles.content}>
        <div className={styles.hero}>
          <p>Rust Empires</p>
          <h1>Community Roadmap</h1>
        </div>
        <p className={styles.intro}>
          See what you can use today and what we’re building next. Open a card for details.
        </p>
        <div className={styles.timeline}>
          {stages.map(({ title, entries }) => (
            <section key={title} className={styles.stage}>
              <h2>{title}</h2>
              {entries.map(({ title, icon: Icon, summary, detail, link }) => (
                <details key={title} className={styles.card}>
                  <summary>
                    <Icon size={22} aria-hidden />
                    <span>
                      <strong>{title}</strong>
                      <small>{summary}</small>
                    </span>
                    <span className={styles.expand} aria-hidden />
                  </summary>
                  <div className={styles.detail}>
                    <p>{detail}</p>
                    {link && <Link to={link.to}>{link.label} →</Link>}
                  </div>
                </details>
              ))}
            </section>
          ))}
        </div>
      </div>
    </main>
  );
}
