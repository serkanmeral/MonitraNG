import * as ExpoCrypto from 'expo-crypto';
import * as SecureStore from 'expo-secure-store';
import { Platform } from 'react-native';

import { keyFromSeed, seedLength, signNonce as signP256 } from './p256Key';

const privateKeyName = 'monitrang.private_key';
const publicKeyName = 'monitrang.public_key';
const accessTokenName = 'monitrang.access_token';
const refreshTokenName = 'monitrang.refresh_token';
const domainName = 'monitrang.token_domain';

export type DeviceSecrets = {
  privateKey: string;
  publicKey: string;
  accessToken: string;
  refreshToken: string;
  domain: string;
};

async function readValue(name: string): Promise<string | null> {
  if (Platform.OS === 'web') {
    return globalThis.localStorage?.getItem(name) ?? null;
  }
  return SecureStore.getItemAsync(name);
}

async function writeValue(name: string, value: string): Promise<void> {
  if (Platform.OS === 'web') {
    globalThis.localStorage?.setItem(name, value);
    return;
  }
  await SecureStore.setItemAsync(name, value);
}

async function deleteValue(name: string): Promise<void> {
  if (Platform.OS === 'web') {
    globalThis.localStorage?.removeItem(name);
    return;
  }
  await SecureStore.deleteItemAsync(name);
}

export async function readDeviceSecrets(): Promise<DeviceSecrets | null> {
  const [privateKey, publicKey, accessToken, refreshToken, domain] = await Promise.all([
    readValue(privateKeyName),
    readValue(publicKeyName),
    readValue(accessTokenName),
    readValue(refreshTokenName),
    readValue(domainName),
  ]);
  if (!privateKey || !publicKey || !accessToken || !refreshToken || !domain) {
    return null;
  }
  return { privateKey, publicKey, accessToken, refreshToken, domain };
}

export async function writeDeviceSecrets(secrets: DeviceSecrets): Promise<void> {
  await Promise.all([
    writeValue(privateKeyName, secrets.privateKey),
    writeValue(publicKeyName, secrets.publicKey),
    writeValue(accessTokenName, secrets.accessToken),
    writeValue(refreshTokenName, secrets.refreshToken),
    writeValue(domainName, secrets.domain),
  ]);
}

export async function clearDeviceSecrets(): Promise<void> {
  await Promise.all([
    deleteValue(privateKeyName),
    deleteValue(publicKeyName),
    deleteValue(accessTokenName),
    deleteValue(refreshTokenName),
    deleteValue(domainName),
  ]);
}

function bytesToBase64(bytes: Uint8Array): string {
  let binary = '';
  bytes.forEach((value) => {
    binary += String.fromCharCode(value);
  });
  return btoa(binary);
}

function bytesFromBase64(value: string): Uint8Array {
  return Uint8Array.from(atob(value), (char) => char.charCodeAt(0));
}

export async function signNonce(privateKey: string, nonce: string): Promise<string> {
  const signed = signP256(bytesFromBase64(privateKey), new TextEncoder().encode(nonce));
  return bytesToBase64(signed);
}

export async function createDeviceKey(): Promise<{ privateKey: string; publicKey: string }> {
  const key = keyFromSeed(ExpoCrypto.getRandomBytes(seedLength()));
  return {
    privateKey: bytesToBase64(key.privateKey),
    publicKey: bytesToBase64(key.publicKey),
  };
}
