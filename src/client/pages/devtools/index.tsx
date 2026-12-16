import { isAdministrator } from '@/lib/role';
import useLogin from '@/lib/client/hooks/useLogin';
import { Button, Card, SimpleGrid, Stack, Text, Title } from '@mantine/core';
import { Link } from 'react-router-dom';

const tools = [
  {
    title: 'Cinematic Studio',
    description: 'Time music, effects and scene cues for Rust events.',
    href: '/devtools/cinematicstudio',
    adminOnly: true,
  },
  {
    title: 'Item Studio',
    description: 'Create and manage custom Rust items.',
    href: '/dashboard/item-studio',
  },
  {
    title: 'Raid Center',
    description: 'Browse raid submissions and track reviews.',
    href: '/dashboard/raids',
  },
  {
    title: 'Quest Studio',
    description: 'Build quests and link objectives to NPC dialogue.',
    href: '/devtools/queststudio',
    adminOnly: true,
  },
  {
    title: 'NPC Studio',
    description: 'Create NPCs, outfits, and branching conversations.',
    href: '/devtools/npcstudio',
    adminOnly: true,
  },
  {
    title: 'Map Hosting',
    description: 'Host versioned Rust maps and copy server download links.',
    href: '/devtools/maps',
    adminOnly: true,
  },
];

export function Component() {
  const { user } = useLogin();
  const availableTools = tools.filter((tool) => !tool.adminOnly || isAdministrator(user?.role));

  return (
    <Stack p='lg' maw={1100} mx='auto'>
      <Title order={1}>Developer Tools</Title>
      <SimpleGrid cols={{ base: 1, sm: 2, lg: 3 }}>
        {availableTools.map(({ title, description, href }) => (
          <Card key={href} withBorder radius='md' p='lg'>
            <Stack h='100%'>
              <Title order={2} size='h4'>
                {title}
              </Title>
              <Text size='sm' c='dimmed'>
                {description}
              </Text>
              <Button component={Link} to={href} mt='auto'>
                Open {title}
              </Button>
            </Stack>
          </Card>
        ))}
      </SimpleGrid>
    </Stack>
  );
}
