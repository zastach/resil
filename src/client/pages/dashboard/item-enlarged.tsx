import { maxSpeakerScale, minSpeakerScale, parseSpeakerScale } from '@/lib/enlarged-deployables';
import { Button, Code, Group, NumberInput, Stack, Text, Title } from '@mantine/core';
import { useClipboard } from '@mantine/hooks';
import { useState } from 'react';

export default function EnlargedDeployables() {
  const [size, setSize] = useState<number | string>(3);
  const clipboard = useClipboard();
  const scale = parseSpeakerScale(String(size));
  const command = scale === null ? '' : `/reitem speaker ${scale}`;

  return (
    <Stack align='flex-start'>
      <Title order={3}>Connected Speaker</Title>
      <Text size='sm'>
        Choose how large a Connected Speaker will be when deployed. Equip one speaker and run the command in
        Rust chat on a server with enlarged deployables enabled.
      </Text>
      <NumberInput
        label='Size multiplier'
        description={`Choose a size from ${minSpeakerScale}× to ${maxSpeakerScale}×.`}
        value={size}
        onChange={(value) => {
          clipboard.reset();
          setSize(value);
        }}
        min={minSpeakerScale}
        max={maxSpeakerScale}
        step={0.25}
        decimalScale={2}
        suffix='×'
        allowNegative={false}
        clampBehavior='none'
        error={size !== '' && scale === null ? 'Enter a size in the supported range.' : undefined}
      />
      {command && (
        <Group>
          <Code>{command}</Code>
          <Button onClick={() => clipboard.copy(command)}>
            {clipboard.copied ? 'Copied' : 'Copy Rust command'}
          </Button>
        </Group>
      )}
    </Stack>
  );
}
