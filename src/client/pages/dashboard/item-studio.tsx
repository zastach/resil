import EnlargedDeployables from './item-enlarged';
import ItemAdmin from './item-admin';
import MediaLibrary from './item-media';
import Keys from './item-keys';
import Phones from './item-phones';
import { Alert, Button, Code, Stack, Tabs, Text, Title } from '@mantine/core';
import { useEffect, useState } from 'react';

export function Component() {
  const [steam, setSteam] = useState<string | null>(null);
  const [admin, setAdmin] = useState(false);
  const [ready, setReady] = useState(false);
  const [busy, setBusy] = useState(true);
  const [code, setCode] = useState('');
  const [error, setError] = useState('');

  async function check() {
    setBusy(true);
    setError('');
    try {
      const response = await fetch('/api/item-studio');
      if (!response.ok) throw new Error('Unable to load your linked player.');
      const result = await response.json();
      setSteam(result.steamId);
      setAdmin(result.admin === true);
      if (result.steamId) setCode('');
      setReady(true);
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }

  useEffect(() => {
    const initialLoad = window.setTimeout(() => void check(), 0);
    return () => window.clearTimeout(initialLoad);
  }, []);

  async function generate() {
    setBusy(true);
    setError('');
    setCode('');
    try {
      const response = await fetch('/api/item-studio/link', { method: 'POST' });
      if (!response.ok) throw new Error('Unable to create a code. Refresh your link status and try again.');
      setCode((await response.json()).code);
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }
  return (
    <Stack p='lg' maw={720}>
      <Title order={2}>RE Item Studio</Title>
      {error && <Alert color='red'>{error}</Alert>}
      {ready &&
        (steam ? (
          <Text>
            Linked Steam player <Code>{steam}</Code>
          </Text>
        ) : (
          <>
            <Text>
              Link your Rust player to this Resil account. Enter the private command in your Rust F1 console.
            </Text>
            <Button disabled={busy} onClick={generate}>
              {code ? 'Replace link code' : 'Create link code'}
            </Button>
            {code && (
              <>
                <Code block>reitem.link {code}</Code>
                <Text size='sm'>
                  This code expires in 10 minutes. After entering it, refresh your link status below.
                </Text>
              </>
            )}
          </>
        ))}
      {steam && (
        <Tabs
          defaultValue={new URLSearchParams(location.search).get('view') === 'photos' ? 'photos' : 'phones'}
          keepMounted={false}
        >
          <Tabs.List>
            <Tabs.Tab value='phones'>Phones</Tabs.Tab>
            <Tabs.Tab value='keys'>Keys</Tabs.Tab>
            <Tabs.Tab value='tapes'>Audio library</Tabs.Tab>
            <Tabs.Tab value='photos'>Photographs</Tabs.Tab>
            <Tabs.Tab value='enlarged'>Enlarged Deployables</Tabs.Tab>
            {admin && <Tabs.Tab value='admin'>Administration</Tabs.Tab>}
          </Tabs.List>
          <Tabs.Panel pt='md' value='phones'>
            <Phones />
          </Tabs.Panel>
          <Tabs.Panel pt='md' value='keys'>
            <Keys admin={admin} />
          </Tabs.Panel>
          <Tabs.Panel pt='md' value='tapes'>
            <MediaLibrary admin={admin} section='tape' />
          </Tabs.Panel>
          <Tabs.Panel pt='md' value='photos'>
            <MediaLibrary admin={admin} section='photo' />
          </Tabs.Panel>
          <Tabs.Panel pt='md' value='enlarged'>
            <EnlargedDeployables />
          </Tabs.Panel>
          {admin && (
            <Tabs.Panel pt='md' value='admin'>
              <ItemAdmin />
            </Tabs.Panel>
          )}
        </Tabs>
      )}
      <Button variant='light' disabled={busy} onClick={check}>
        Refresh link status
      </Button>
    </Stack>
  );
}
