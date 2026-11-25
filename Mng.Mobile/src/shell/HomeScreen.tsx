import { Ionicons } from '@expo/vector-icons';
import { Pressable, StyleSheet, Text, View } from 'react-native';

import type { DeviceStatus, ShellModule } from '../core/deviceApi';
import { blue, body, font, ink, line, muted, paper, Wordmark } from './brand';

type Props = {
  serverOrigin: string;
  personName: string | null;
  status: DeviceStatus;
  modules: ShellModule[];
  onOpenModule: (key: string) => void;
  onChangeAddress: () => void;
  onRefresh: () => void;
  refreshing: boolean;
};

function statusLabel(status: DeviceStatus): string {
  if (status === 'valid') return 'Geçerli';
  if (status === 'pending') return 'Onay bekliyor';
  if (status === 'unknown') return 'Bakılamadı';
  return 'Yok';
}

export function HomeScreen({
  serverOrigin,
  personName,
  status,
  modules,
  onOpenModule,
  onChangeAddress,
  onRefresh,
  refreshing,
}: Props) {
  const known = status === 'valid' && personName ? personName : null;
  const headline = known ?? (status === 'pending' ? 'Onay bekliyor' : 'Merhaba');
  const note = known
    ? null
    : status === 'pending'
      ? 'Onay gelince adınız burada görünür.'
      : 'Telefon anahtarı henüz tanınmıyor.';

  return (
    <View style={styles.screen}>
      <View style={styles.bar}>
        <Wordmark />
        <Pressable
          accessibilityRole="button"
          accessibilityLabel="Sunucu adresini değiştir"
          onPress={onChangeAddress}
          style={styles.action}
        >
          <Ionicons name="globe-outline" size={22} color={ink} />
        </Pressable>
      </View>
      <View style={styles.main}>
        <Text style={styles.headline}>{headline}</Text>
        {note ? <Text style={styles.note}>{note}</Text> : null}
        {status !== 'valid' ? (
          <Pressable accessibilityRole="button" disabled={refreshing} style={styles.button} onPress={onRefresh}>
            <Text style={styles.buttonText}>{refreshing ? 'Bakılıyor' : 'Onayı kontrol et'}</Text>
          </Pressable>
        ) : null}
        {modules.length > 0 ? (
          <View style={styles.tiles}>
            {modules.map((module) => (
              <Pressable
                key={module.key}
                accessibilityRole="button"
                accessibilityLabel={module.title}
                onPress={() => onOpenModule(module.key)}
                style={styles.tile}
              >
                <Ionicons name="qr-code-outline" size={22} color={blue} />
                <View style={styles.tileCopy}>
                  <Text style={styles.tileTitle}>{module.title}</Text>
                  <Text style={styles.tileNote}>Kapı kodunu okut</Text>
                </View>
              </Pressable>
            ))}
          </View>
        ) : null}
      </View>
      {status === 'valid' ? null : (
        <View style={styles.footer}>
          <Text style={styles.footerText}>{serverOrigin}</Text>
          <Text style={styles.footerText}>Anahtar · {statusLabel(status)}</Text>
        </View>
      )}
    </View>
  );
}

const styles = StyleSheet.create({
  screen: {
    flex: 1,
    backgroundColor: paper,
  },
  bar: {
    height: 64,
    paddingHorizontal: 20,
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
  },
  action: {
    width: 40,
    height: 40,
    alignItems: 'center',
    justifyContent: 'center',
  },
  main: {
    flex: 1,
    paddingHorizontal: 24,
    paddingTop: 28,
  },
  headline: {
    fontFamily: font.semibold,
    fontSize: 32,
    letterSpacing: -0.6,
    color: ink,
  },
  note: {
    marginTop: 8,
    fontFamily: font.regular,
    fontSize: 16,
    lineHeight: 22,
    color: body,
  },
  button: {
    marginTop: 20,
    height: 48,
    borderRadius: 24,
    backgroundColor: blue,
    alignItems: 'center',
    justifyContent: 'center',
  },
  buttonText: {
    fontFamily: font.semibold,
    color: '#fff',
    fontSize: 16,
  },
  tiles: {
    marginTop: 36,
    gap: 12,
  },
  tile: {
    minHeight: 76,
    borderRadius: 18,
    backgroundColor: '#fff',
    borderWidth: 1,
    borderColor: line,
    flexDirection: 'row',
    alignItems: 'center',
    paddingHorizontal: 18,
    gap: 14,
  },
  tileCopy: { flex: 1 },
  tileTitle: {
    fontFamily: font.semibold,
    fontSize: 18,
    color: ink,
  },
  tileNote: {
    fontFamily: font.regular,
    fontSize: 14,
    color: muted,
  },
  footer: {
    paddingHorizontal: 24,
    paddingBottom: 20,
    gap: 2,
  },
  footerText: {
    fontFamily: font.regular,
    fontSize: 13,
    color: muted,
  },
});
