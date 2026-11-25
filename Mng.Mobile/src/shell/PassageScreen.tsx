import { CameraView, useCameraPermissions } from 'expo-camera';
import { useEffect, useRef, useState } from 'react';
import { Linking, Pressable, StyleSheet, Text, View } from 'react-native';

import { confirmPassage, previewPassage, SessionExpiredError, type PassagePreview, type PassageResult } from '../core/deviceApi';
import { readPassageNonce } from '../core/passageLink';
import { signNonce } from '../core/deviceVault';
import { blue, body, danger, font, ink, line, muted, paper } from './brand';

type Props = {
  serverOrigin: string;
  accessToken: string;
  publicKey: string;
  privateKey: string;
  onClose: () => void;
  onSessionExpired: () => void;
};

const clock = new Intl.DateTimeFormat('tr-TR', {
  timeZone: 'Europe/Istanbul',
  hour: '2-digit',
  minute: '2-digit',
  second: '2-digit',
});

function directionLabel(value?: string | null): string {
  if (value === 'in') return 'Giriş';
  if (value === 'out') return 'Çıkış';
  if (value === 'break') return 'Mola';
  if (value === 'return') return 'Dönüş';
  return '';
}

function resultText(item: PassageResult): string {
  const greeting = item.greeting?.trim();
  if (greeting) return greeting;
  const label = directionLabel(item.direction);
  return label ? `${label} kaydedildi` : 'Geçiş kaydedildi';
}

function failureCopy(item: PassageResult): { title: string; detail: string } {
  const which = directionLabel(item.direction) || 'Geçiş';
  if (item.result === 'ignored') {
    return {
      title: `${which} yazılmadı`,
      detail: 'Aynı işlem otuz saniye içinde yeniden sayılmaz.',
    };
  }
  return {
    title: `${which} kaydedilemedi`,
    detail: item.message || 'Tekrar deneyin.',
  };
}

export function PassageScreen({ serverOrigin, accessToken, publicKey, privateKey, onClose, onSessionExpired }: Props) {
  const [permission, requestPermission] = useCameraPermissions();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [nonce, setNonce] = useState<string | null>(null);
  const [preview, setPreview] = useState<PassagePreview | null>(null);
  const [result, setResult] = useState<PassageResult | null>(null);
  const [now, setNow] = useState(() => clock.format(new Date()));
  const [lensReady, setLensReady] = useState(false);
  const asked = useRef(false);
  const lens = useRef<CameraView>(null);
  const hold = useRef<string | null>(null);
  const rejected = useRef<string | null>(null);
  const closeRef = useRef(onClose);
  closeRef.current = onClose;

  useEffect(() => {
    const timer = setInterval(() => setNow(clock.format(new Date())), 1000);
    return () => clearInterval(timer);
  }, []);

  useEffect(() => {
    const leave = result?.result === 'accepted' || preview?.status === 'complete';
    if (!leave) return;
    const timer = setTimeout(() => closeRef.current(), 3000);
    return () => clearTimeout(timer);
  }, [result, preview]);

  useEffect(() => {
    if (!permission || permission.granted || !permission.canAskAgain || asked.current) {
      return;
    }
    asked.current = true;
    void requestPermission();
  }, [permission, requestPermission]);

  async function claim(next: string) {
    setBusy(true);
    setError(null);
    setResult(null);
    setLensReady(false);
    try {
      const view = await previewPassage(accessToken, publicKey, next);
      if (view.status === 'ready' || view.status === 'complete') {
        setNonce(next);
        setPreview(view);
        return;
      }
      setNonce(null);
      setPreview(null);
      setError(view.message || 'Kod ayrılamadı.');
    } catch (err) {
      if (err instanceof SessionExpiredError) {
        onSessionExpired();
        return;
      }
      setNonce(null);
      setPreview(null);
      hold.current = null;
      setError(err instanceof Error ? err.message : 'Kod ayrılamadı.');
    } finally {
      setBusy(false);
    }
  }

  function onBarcodeScanned(scan: { data: string }) {
    const next = readPassageNonce(scan.data, serverOrigin);
    if (!next) {
      if (rejected.current !== scan.data) {
        rejected.current = scan.data;
        setError('Kodun adresi bu sunucuya ait değil.');
      }
      return;
    }
    if (preview?.status === 'complete' || hold.current === next) {
      return;
    }
    hold.current = next;
    void claim(next);
  }

  async function confirm(action: string) {
    if (!nonce || !preview) return;
    setBusy(true);
    setError(null);
    try {
      let photo: string | null = null;
      if (preview.photoRequired) {
        if (!permission?.granted || !lensReady || lens.current == null) {
          setError('Geçiş karesi için kamera gerekli.');
          return;
        }
        const shot = await lens.current.takePictureAsync({ quality: 0.3, base64: true, exif: false });
        photo = shot.base64 ?? null;
        if (!photo) {
          setError('Fotoğraf alınamadı.');
          return;
        }
      }
      const signature = await signNonce(privateKey, nonce);
      const saved = await confirmPassage(accessToken, publicKey, nonce, signature, photo, action);
      setResult(saved);
    } catch (err) {
      if (err instanceof SessionExpiredError) {
        onSessionExpired();
        return;
      }
      setError(err instanceof Error ? err.message : 'Geçiş kaydedilemedi.');
    } finally {
      setBusy(false);
    }
  }

  const action = directionLabel(preview?.direction);
  const breakLabel = directionLabel(preview?.breakAction);
  const cameraOpen = preview == null && permission?.granted === true;
  const closed = preview?.status === 'complete';
  const saved = result?.result === 'accepted';
  const outcome = saved && result ? resultText(result) : closed ? preview?.message || 'Bugünkü geçiş tamam.' : null;
  const failure = result != null && !saved ? failureCopy(result) : null;
  const showLens = preview?.photoRequired === true && result == null && !closed;

  return (
    <View style={styles.screen}>
      <View style={styles.bar}>
        <Pressable accessibilityRole="button" onPress={onClose} style={styles.back}>
          <Text style={styles.backText}>Geri</Text>
        </Pressable>
        <Text style={styles.clock}>{now}</Text>
      </View>
      {preview == null ? (
        <View style={styles.scan}>
          {cameraOpen ? (
            <>
              <CameraView
                facing="back"
                barcodeScannerSettings={{ barcodeTypes: ['qr'] }}
                onBarcodeScanned={busy ? undefined : onBarcodeScanned}
                style={styles.camera}
              />
              <View pointerEvents="none" style={styles.finder}>
                <View style={styles.frame}>
                  <View style={[styles.corner, styles.cornerNw]} />
                  <View style={[styles.corner, styles.cornerNe]} />
                  <View style={[styles.corner, styles.cornerSw]} />
                  <View style={[styles.corner, styles.cornerSe]} />
                </View>
                <Text style={styles.caption}>{busy ? 'Kod ayrılıyor' : 'Kodu çerçeveye alın'}</Text>
                {error != null ? (
                  <View style={styles.scanError}>
                    <Text style={styles.scanErrorText}>{error}</Text>
                  </View>
                ) : null}
              </View>
            </>
          ) : (
            <View style={styles.permission}>
              <Text style={styles.lead}>
                {permission == null ? 'Kamera açılıyor.' : 'Kapı kodunu okumak için kamera gerekli.'}
              </Text>
              {permission != null && !permission.granted ? (
                <Pressable
                  accessibilityRole="button"
                  onPress={() => {
                    if (permission.canAskAgain) {
                      void requestPermission();
                      return;
                    }
                    void Linking.openSettings();
                  }}
                  style={styles.button}
                >
                  <Text style={styles.buttonText}>{permission.canAskAgain ? 'Kameraya izin ver' : 'Ayarları aç'}</Text>
                </Pressable>
              ) : null}
            </View>
          )}
          {error != null && !cameraOpen ? <Text style={styles.error}>{error}</Text> : null}
        </View>
      ) : (
        <View style={styles.decision}>
          <View style={styles.identity}>
            <View style={styles.identityCopy}>
              <Text style={styles.person}>{preview.personName || '—'}</Text>
              <Text style={styles.place}>
                {[preview.locationTitle, preview.doorTitle].filter(Boolean).join(' · ') || '—'}
              </Text>
            </View>
            {showLens && permission?.granted ? (
              <CameraView
                ref={lens}
                facing="front"
                mode="picture"
                mute
                onCameraReady={() => setLensReady(true)}
                style={styles.portrait}
              />
            ) : null}
          </View>
          {showLens && permission != null && !permission.granted ? (
            <View style={styles.permission}>
              <Text style={styles.lead}>Geçiş karesi için kamera gerekli. Ayarlardan açabilirsiniz.</Text>
              <Pressable
                accessibilityRole="button"
                onPress={() => {
                  if (permission.canAskAgain) {
                    void requestPermission();
                    return;
                  }
                  void Linking.openSettings();
                }}
                style={styles.button}
              >
                <Text style={styles.buttonText}>{permission.canAskAgain ? 'Kameraya izin ver' : 'Ayarları aç'}</Text>
              </Pressable>
            </View>
          ) : null}
          {failure != null ? (
            <View style={styles.failure}>
              <Text style={styles.failureTitle}>{failure.title}</Text>
              <Text style={styles.failureDetail}>{failure.detail}</Text>
            </View>
          ) : outcome != null ? (
            <View style={styles.outcome}>
              <Text style={styles.outcomeText}>{outcome}</Text>
            </View>
          ) : (action || breakLabel) && (!showLens || permission?.granted) ? (
            <View style={styles.actions}>
              {action ? (
                <Pressable accessibilityRole="button" disabled={busy} onPress={() => void confirm(preview.direction || '')} style={styles.button}>
                  <Text style={styles.buttonText}>{busy ? 'Kaydediliyor' : action}</Text>
                </Pressable>
              ) : null}
              {breakLabel ? (
                <Pressable accessibilityRole="button" disabled={busy} onPress={() => void confirm(preview.breakAction || '')} style={[styles.button, styles.alt]}>
                  <Text style={[styles.buttonText, styles.altText]}>{busy ? 'Kaydediliyor' : breakLabel}</Text>
                </Pressable>
              ) : null}
            </View>
          ) : null}
          {error != null ? <Text style={styles.error}>{error}</Text> : null}
        </View>
      )}
    </View>
  );
}

const styles = StyleSheet.create({
  screen: { flex: 1, backgroundColor: paper },
  bar: {
    height: 56,
    paddingHorizontal: 20,
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
  },
  back: { height: 40, justifyContent: 'center' },
  backText: { fontFamily: font.medium, color: blue, fontSize: 16 },
  clock: { fontFamily: font.medium, fontSize: 18, fontVariant: ['tabular-nums'], color: ink },
  scan: { flex: 1, backgroundColor: ink },
  camera: { flex: 1 },
  finder: { ...StyleSheet.absoluteFill, alignItems: 'center', justifyContent: 'center' },
  frame: { width: '72%', aspectRatio: 1, maxWidth: 320 },
  corner: { position: 'absolute', width: 28, height: 28, borderColor: '#fff' },
  cornerNw: { top: 0, left: 0, borderTopWidth: 2, borderLeftWidth: 2 },
  cornerNe: { top: 0, right: 0, borderTopWidth: 2, borderRightWidth: 2 },
  cornerSw: { bottom: 0, left: 0, borderBottomWidth: 2, borderLeftWidth: 2 },
  cornerSe: { bottom: 0, right: 0, borderBottomWidth: 2, borderRightWidth: 2 },
  caption: {
    position: 'absolute',
    bottom: 36,
    fontFamily: font.medium,
    fontSize: 16,
    color: '#fff',
  },
  scanError: {
    position: 'absolute',
    left: 24,
    right: 24,
    bottom: 84,
    borderRadius: 16,
    backgroundColor: '#fff',
    paddingHorizontal: 16,
    paddingVertical: 14,
  },
  scanErrorText: { fontFamily: font.semibold, fontSize: 16, lineHeight: 22, color: danger },
  lead: { fontFamily: font.regular, fontSize: 16, lineHeight: 22, color: body },
  permission: { flex: 1, justifyContent: 'center', paddingHorizontal: 24, gap: 16, backgroundColor: paper },
  decision: { flex: 1, justifyContent: 'center', paddingHorizontal: 24, paddingBottom: 48 },
  identity: { flexDirection: 'row', alignItems: 'center', gap: 16 },
  identityCopy: { flex: 1 },
  person: { fontFamily: font.semibold, fontSize: 32, letterSpacing: -0.6, color: ink },
  place: { marginTop: 8, fontFamily: font.regular, fontSize: 18, color: muted },
  portrait: { width: 72, height: 96, borderRadius: 16, overflow: 'hidden', backgroundColor: ink },
  actions: { marginTop: 36, gap: 12 },
  button: {
    height: 56,
    borderRadius: 28,
    backgroundColor: blue,
    alignItems: 'center',
    justifyContent: 'center',
  },
  alt: { backgroundColor: '#fff', borderWidth: 1, borderColor: line },
  buttonText: { fontFamily: font.semibold, color: '#fff', fontSize: 18 },
  altText: { color: blue },
  outcome: { marginTop: 36, minHeight: 56, justifyContent: 'center' },
  outcomeText: { fontFamily: font.semibold, fontSize: 22, lineHeight: 30, color: ink },
  failure: { marginTop: 36, minHeight: 56, justifyContent: 'center', gap: 6 },
  failureTitle: { fontFamily: font.semibold, fontSize: 26, lineHeight: 32, color: danger },
  failureDetail: { fontFamily: font.regular, fontSize: 16, lineHeight: 22, color: danger },
  error: { marginTop: 16, fontFamily: font.semibold, fontSize: 18, lineHeight: 24, color: danger },
});
