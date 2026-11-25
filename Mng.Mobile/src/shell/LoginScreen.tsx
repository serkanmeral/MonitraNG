import { useState } from 'react';
import { Pressable, StyleSheet, Text, TextInput, View } from 'react-native';

import { blue, body, danger, font, ink, line, muted, paper, Wordmark } from './brand';

type Props = {
  notice?: string | null;
  onSubmit: (username: string, password: string, domain: string) => Promise<void>;
};

export function LoginScreen({ notice, onSubmit }: Props) {
  const [domain, setDomain] = useState('');
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function submit() {
    if (!username.trim() || !password) {
      setError('Kullanıcı adı ve şifre gerekli.');
      return;
    }
    setBusy(true);
    setError(null);
    try {
      await onSubmit(username, password, domain);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Giriş başarısız.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <View style={styles.column}>
      <Wordmark />
      <Text style={styles.title}>Giriş</Text>
      <Text style={styles.body}>Bu giriş kapıya geçiş yazmaz. Telefon kendi anahtarını üretir.</Text>
      {notice ? <Text style={styles.error}>{notice}</Text> : null}
      <TextInput
        accessibilityLabel="Alan"
        autoCapitalize="none"
        autoCorrect={false}
        placeholder="Alan"
        style={styles.input}
        value={domain}
        onChangeText={setDomain}
      />
      <TextInput
        accessibilityLabel="Kullanıcı adı"
        autoCapitalize="none"
        autoCorrect={false}
        placeholder="Kullanıcı adı"
        style={styles.input}
        value={username}
        onChangeText={setUsername}
      />
      <Text style={styles.hint}>Alan boşsa kullanıcı adını alan@kullanici biçiminde yazın.</Text>
      <TextInput
        accessibilityLabel="Şifre"
        autoCapitalize="none"
        autoCorrect={false}
        placeholder="Şifre"
        secureTextEntry
        style={styles.input}
        value={password}
        onChangeText={setPassword}
        onSubmitEditing={() => {
          void submit();
        }}
      />
      {error != null ? <Text style={styles.error}>{error}</Text> : null}
      <Pressable accessibilityRole="button" disabled={busy} style={styles.button} onPress={() => void submit()}>
        <Text style={styles.buttonText}>{busy ? 'Bekleyin' : 'Giriş'}</Text>
      </Pressable>
    </View>
  );
}

const styles = StyleSheet.create({
  column: {
    width: '100%',
    maxWidth: 480,
    alignSelf: 'center',
    padding: 24,
    gap: 8,
    backgroundColor: paper,
    flex: 1,
  },
  title: {
    marginTop: 28,
    fontFamily: font.semibold,
    fontSize: 28,
    letterSpacing: -0.4,
    color: ink,
  },
  body: {
    fontFamily: font.regular,
    fontSize: 16,
    lineHeight: 22,
    color: body,
    marginBottom: 12,
  },
  hint: {
    fontFamily: font.regular,
    fontSize: 13,
    color: muted,
    marginBottom: 8,
  },
  input: {
    borderWidth: 1,
    borderColor: line,
    borderRadius: 12,
    backgroundColor: '#fff',
    paddingHorizontal: 14,
    paddingVertical: 12,
    fontFamily: font.regular,
    fontSize: 16,
    color: ink,
  },
  error: {
    fontFamily: font.regular,
    color: danger,
    fontSize: 14,
  },
  button: {
    marginTop: 16,
    height: 52,
    borderRadius: 26,
    backgroundColor: blue,
    alignItems: 'center',
    justifyContent: 'center',
  },
  buttonText: {
    fontFamily: font.semibold,
    color: '#fff',
    fontSize: 16,
  },
});
