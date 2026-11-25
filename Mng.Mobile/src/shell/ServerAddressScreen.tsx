import { useState } from 'react';
import {
  KeyboardAvoidingView,
  Platform,
  Pressable,
  StyleSheet,
  Text,
  TextInput,
  View,
} from 'react-native';

import {
  parseServerAddress,
  serverAddressMessage,
  type ServerAddressError,
} from '../core/serverAddress';
import { blue, body, danger, font, ink, line, paper, Wordmark } from './brand';

type Props = {
  initialText: string;
  onSave: (origin: string) => void;
  onCancel?: () => void;
};

export function ServerAddressScreen({ initialText, onSave, onCancel }: Props) {
  const [text, setText] = useState(initialText);
  const [error, setError] = useState<ServerAddressError | null>(null);

  function submit() {
    const parsed = parseServerAddress(text);
    if (!parsed.ok) {
      setError(parsed.error);
      return;
    }
    setError(null);
    onSave(parsed.origin);
  }

  return (
    <KeyboardAvoidingView
      style={styles.screen}
      behavior={Platform.OS === 'ios' ? 'padding' : undefined}
    >
      <View style={styles.column}>
        {onCancel == null ? (
          <Wordmark />
        ) : (
          <Pressable accessibilityRole="button" onPress={onCancel} style={styles.back}>
            <Text style={styles.backText}>Geri</Text>
          </Pressable>
        )}
        <Text style={styles.title}>Sunucu adresi</Text>
        <Text style={styles.body}>Uygulama bu adrese bağlanır.</Text>
        <TextInput
          accessibilityLabel="Adres"
          autoCapitalize="none"
          autoCorrect={false}
          inputMode="url"
          keyboardType="url"
          style={styles.input}
          value={text}
          onChangeText={setText}
          onSubmitEditing={submit}
        />
        {error != null ? <Text style={styles.error}>{serverAddressMessage(error)}</Text> : null}
        <Pressable accessibilityRole="button" style={styles.button} onPress={submit}>
          <Text style={styles.buttonText}>Kaydet</Text>
        </Pressable>
      </View>
    </KeyboardAvoidingView>
  );
}

const styles = StyleSheet.create({
  screen: {
    flex: 1,
    backgroundColor: '#f8fafc',
  },
  column: {
    width: '100%',
    maxWidth: 480,
    alignSelf: 'center',
    padding: 24,
    gap: 8,
  },
  back: {
    alignSelf: 'flex-start',
    minHeight: 40,
    justifyContent: 'center',
    marginBottom: 8,
  },
  backText: {
    fontFamily: font.medium,
    fontSize: 16,
    color: blue,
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
    marginBottom: 16,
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
