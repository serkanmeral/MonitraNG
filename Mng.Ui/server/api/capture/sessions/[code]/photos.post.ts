import {
  CAPTURE_MAX_BYTES,
  getCaptureSession,
  liveStatus,
  photoFileName,
  sniffPhoto,
} from '../../../../utils/captureSessions';

function resourceIdOf(raw: unknown): string {
  if (!raw || typeof raw !== 'object') return '';
  const row = raw as Record<string, unknown>;
  const direct = row.id ?? row.Id;
  if (typeof direct === 'string' && direct.trim()) return direct.trim();
  const nested = row.data ?? row.Data;
  if (nested && typeof nested === 'object') {
    const inner = nested as Record<string, unknown>;
    const id = inner.id ?? inner.Id;
    if (typeof id === 'string' && id.trim()) return id.trim();
  }
  return '';
}

export default defineEventHandler(async (event) => {
  const code = getRouterParam(event, 'code')?.trim() || '';
  const session = code ? getCaptureSession(code) : null;
  if (!session) {
    throw createError({ statusCode: 404, statusMessage: 'Bu kodun süresi doldu.' });
  }
  const status = liveStatus(session);
  if (status === 'expired' || status === 'cancelled' || status === 'done') {
    throw createError({ statusCode: 410, statusMessage: 'Bu kod artık fotoğraf kabul etmiyor.' });
  }
  if (status === 'uploading') {
    throw createError({ statusCode: 409, statusMessage: 'Bir yükleme sürüyor.' });
  }
  if (session.uploaded >= session.maxFiles) {
    throw createError({ statusCode: 409, statusMessage: 'Bu kod için fotoğraf sınırı doldu.' });
  }

  const parts = await readMultipartFormData(event);
  const file = parts?.find((part) => part.name === 'file' && part.data?.length);
  if (!file?.data?.length) {
    throw createError({ statusCode: 400, statusMessage: 'Fotoğraf seçilmedi.' });
  }
  if (file.data.length > CAPTURE_MAX_BYTES) {
    throw createError({ statusCode: 413, statusMessage: 'Fotoğraf 10 MB sınırını aşıyor.' });
  }
  const kind = sniffPhoto(file.data);
  if (!kind) {
    throw createError({ statusCode: 415, statusMessage: 'Yalnızca fotoğraf gönderilebilir.' });
  }

  const config = useRuntimeConfig();
  const gateway = String(config.public.gatewayUrl || '').replace(/\/$/, '');
  if (!gateway) {
    throw createError({ statusCode: 500, statusMessage: 'Ağ geçidi ayarı yok.' });
  }

  session.status = 'uploading';
  const name = photoFileName(kind.ext);
  try {
    const created = await $fetch(`${gateway}/documents/api/v1/resources/file`, {
      method: 'POST',
      headers: {
        Authorization: `Bearer ${session.accessToken}`,
        'Content-Type': 'application/json',
      },
      body: {
        parentId: session.folderId,
        name,
        originalFileName: name,
        content: Buffer.from(file.data).toString('base64'),
        mimeType: kind.mime,
        extension: kind.ext,
        size: file.data.length,
      },
    });
    const resourceId = resourceIdOf(created);
    if (!resourceId) throw new Error('Dosya kimliği okunamadı.');

    await $fetch(`${gateway}/data/api/v1/data/dm_resource_links`, {
      method: 'POST',
      headers: {
        Authorization: `Bearer ${session.accessToken}`,
        'Content-Type': 'application/json',
      },
      body: {
        resourceId,
        targetModule: 'dataGateway',
        targetType: 'datasetRow',
        targetId: session.dataId,
        datasetName: session.datasetName,
        relationType: session.relationType,
      },
    });

    session.uploaded += 1;
    session.resourceIds.push(resourceId);
    session.status = 'opened';
    return {
      resourceId,
      uploaded: session.uploaded,
      remaining: Math.max(0, session.maxFiles - session.uploaded),
    };
  } catch (error: unknown) {
    session.status = 'opened';
    const known = error as { statusCode?: number; statusMessage?: string; data?: { message?: string; statusMessage?: string } };
    if (known.statusCode === 401) {
      throw createError({ statusCode: 401, statusMessage: 'Bilgisayar oturumunun süresi doldu. Yeni kod açın.' });
    }
    const text = known.data?.message || known.data?.statusMessage || known.statusMessage || '';
    const message = text && text.length < 180 ? text : 'Fotoğraf bağlanamadı.';
    throw createError({ statusCode: 502, statusMessage: message });
  }
});
