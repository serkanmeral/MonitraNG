import { useEffect, useState } from 'react';
import { StyleSheet, View } from 'react-native';
import { SafeAreaProvider, SafeAreaView } from 'react-native-safe-area-context';
import { StatusBar } from 'expo-status-bar';
import { Inter_400Regular, Inter_500Medium, Inter_600SemiBold, Inter_700Bold, useFonts } from '@expo-google-fonts/inter';

import {
  enrollDevice,
  listModules,
  login,
  readDeviceStatus,
  refreshSession,
  SessionExpiredError,
  type DeviceStatus,
  type ShellModule,
} from './src/core/deviceApi';
import { clearDeviceSecrets, createDeviceKey, readDeviceSecrets, writeDeviceSecrets, type DeviceSecrets } from './src/core/deviceVault';
import { defaultServerOrigin } from './src/core/serverAddress';
import { readServerOrigin, writeServerOrigin } from './src/core/serverAddressStore';
import { HomeScreen } from './src/shell/HomeScreen';
import { PassageScreen } from './src/shell/PassageScreen';
import { LoginScreen } from './src/shell/LoginScreen';
import { ServerAddressScreen } from './src/shell/ServerAddressScreen';

export default function App() {
  const [fontsLoaded] = useFonts({
    Inter_400Regular,
    Inter_500Medium,
    Inter_600SemiBold,
    Inter_700Bold,
  });
  const [origin, setOrigin] = useState<string | null | undefined>(undefined);
  const [editing, setEditing] = useState(false);
  const [hasKey, setHasKey] = useState(false);
  const [status, setStatus] = useState<DeviceStatus>('none');
  const [personName, setPersonName] = useState<string | null>(null);
  const [modules, setModules] = useState<ShellModule[]>([]);
  const [secrets, setSecrets] = useState<DeviceSecrets | null>(null);
  const [passage, setPassage] = useState(false);
  const [refreshing, setRefreshing] = useState(false);
  const [loginNotice, setLoginNotice] = useState<string | null>(null);

  useEffect(() => {
    let active = true;
    Promise.all([readServerOrigin(), readDeviceSecrets()]).then(([savedOrigin, secrets]) => {
      if (!active) return;
      setOrigin(savedOrigin);
      setHasKey(secrets != null);
      setSecrets(secrets);
      if (secrets) {
        setStatus('unknown');
        void refreshStatus();
      }
    });
    return () => {
      active = false;
    };
  }, []);

  async function saveOrigin(next: string) {
    const previous = origin;
    if (previous && previous !== next) {
      await clearDeviceSecrets();
      setHasKey(false);
      setSecrets(null);
      setPassage(false);
      setStatus('none');
      setPersonName(null);
      setModules([]);
    }
    await writeServerOrigin(next);
    setOrigin(next);
    setEditing(false);
  }

  function expireSession() {
    setLoginNotice('Oturum kapandı. Yeniden giriş yapın.');
    setPassage(false);
    setHasKey(false);
  }

  async function signIn(username: string, password: string, domain: string) {
    const tokens = await login(username, password, domain);
    const existing = await readDeviceSecrets();
    const key = existing?.privateKey && existing.publicKey
      ? { privateKey: existing.privateKey, publicKey: existing.publicKey }
      : await createDeviceKey();
    const stored = {
      privateKey: key.privateKey,
      publicKey: key.publicKey,
      accessToken: tokens.accessToken,
      refreshToken: tokens.refreshToken,
      domain: tokens.domain,
    };
    await writeDeviceSecrets(stored);
    setSecrets(stored);
    let enrolled;
    try {
      enrolled = await enrollDevice(tokens.accessToken, key.publicKey);
    } catch (error) {
      await clearDeviceSecrets();
      setSecrets(null);
      throw error;
    }
    setLoginNotice(null);
    setHasKey(true);
    setStatus(enrolled.status);
    setPersonName(enrolled.personName);
    setModules(await listModules(tokens.accessToken));
  }

  async function refreshStatus() {
    const secrets = await readDeviceSecrets();
    if (!secrets) {
      setHasKey(false);
      return;
    }
    setRefreshing(true);
    try {
      let accessToken = secrets.accessToken;
      let view;
      try {
        view = await readDeviceStatus(accessToken, secrets.publicKey);
      } catch {
        const renewed = await refreshSession(secrets.refreshToken, secrets.domain);
        accessToken = renewed.accessToken;
        const stored = { ...secrets, accessToken, refreshToken: renewed.refreshToken };
        await writeDeviceSecrets(stored);
        setSecrets(stored);
        view = await readDeviceStatus(accessToken, secrets.publicKey);
      }
      if (view.status === 'none') {
        await clearDeviceSecrets();
        setHasKey(false);
        setSecrets(null);
        setPassage(false);
        setStatus('none');
        setPersonName(null);
        setModules([]);
        return;
      }
      setStatus(view.status);
      setPersonName(view.personName);
      setModules(await listModules(accessToken));
    } catch (error) {
      if (error instanceof SessionExpiredError) {
        expireSession();
        return;
      }
      setStatus('unknown');
    } finally {
      setRefreshing(false);
    }
  }

  const askForAddress = origin == null || editing;

  return (
    <SafeAreaProvider>
      <SafeAreaView style={styles.screen}>
        <StatusBar style="dark" />
        {!fontsLoaded || origin === undefined ? (
          <View style={styles.screen} />
        ) : askForAddress ? (
          <ServerAddressScreen
            initialText={origin ?? defaultServerOrigin}
            onSave={(next) => {
              void saveOrigin(next);
            }}
            onCancel={origin == null ? undefined : () => setEditing(false)}
          />
        ) : !hasKey ? (
          <LoginScreen notice={loginNotice} onSubmit={signIn} />
        ) : passage && secrets != null ? (
          <PassageScreen
            serverOrigin={origin}
            accessToken={secrets.accessToken}
            publicKey={secrets.publicKey}
            privateKey={secrets.privateKey}
            onClose={() => setPassage(false)}
            onSessionExpired={expireSession}
          />
        ) : (
          <HomeScreen
            serverOrigin={origin}
            personName={personName}
            status={status}
            modules={modules}
            refreshing={refreshing}
            onChangeAddress={() => setEditing(true)}
            onOpenModule={(key) => {
              if (key === 'pdks') setPassage(true);
            }}
            onRefresh={() => {
              void refreshStatus();
            }}
          />
        )}
      </SafeAreaView>
    </SafeAreaProvider>
  );
}

const styles = StyleSheet.create({
  screen: {
    flex: 1,
    backgroundColor: '#f8fafc',
  },
});
