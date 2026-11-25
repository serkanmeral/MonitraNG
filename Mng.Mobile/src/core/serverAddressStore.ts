import AsyncStorage from '@react-native-async-storage/async-storage';

import { parseServerAddress } from './serverAddress';

const storageKey = 'monitrang.server_origin';

export async function readServerOrigin(): Promise<string | null> {
  const raw = await AsyncStorage.getItem(storageKey);
  if (raw == null) {
    return null;
  }
  const parsed = parseServerAddress(raw);
  return parsed.ok ? parsed.origin : null;
}

export async function writeServerOrigin(origin: string): Promise<void> {
  const parsed = parseServerAddress(origin);
  if (!parsed.ok) {
    throw new Error('https origin required');
  }
  await AsyncStorage.setItem(storageKey, parsed.origin);
}
