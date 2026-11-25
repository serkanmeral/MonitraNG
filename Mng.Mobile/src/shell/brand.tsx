import { Image, StyleSheet, Text, View } from 'react-native';

export const ink = '#0f172a';
export const muted = '#64748b';
export const body = '#334155';
export const line = '#e2e8f0';
export const paper = '#f8fafc';
export const blue = '#1d4ed8';
export const sky = '#38bdf8';
export const danger = '#b91c1c';

export const font = {
  regular: 'Inter_400Regular',
  medium: 'Inter_500Medium',
  semibold: 'Inter_600SemiBold',
  bold: 'Inter_700Bold',
};

const mark = require('../../assets/monitrang-mark.png');

export function Wordmark() {
  return (
    <View style={styles.row}>
      <Image source={mark} style={styles.mark} />
      <Text style={styles.word}>
        <Text style={styles.monitra}>Monitra</Text>
        <Text style={styles.ng}>NG</Text>
      </Text>
    </View>
  );
}

const styles = StyleSheet.create({
  row: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 10,
  },
  mark: {
    width: 36,
    height: 36,
    borderRadius: 9,
  },
  word: {
    fontSize: 22,
    letterSpacing: -0.4,
  },
  monitra: {
    fontFamily: font.semibold,
    color: ink,
  },
  ng: {
    fontFamily: font.bold,
    color: sky,
  },
});
