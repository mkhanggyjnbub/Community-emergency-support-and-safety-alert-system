import { ekycApi } from '../api/ekycApi.js';
import { authService } from './authService.js';
const data = r => { if (r?.success !== true) throw new Error(r?.message || 'Identity verification is unavailable.'); return r.data; };
export const ekycService = {
  async requireAccess() {
    const session = await authService.getSession();
    if (!session || (session.loginType !== 'USER' || !['Customer', 'Supporter'].includes(session.role)))
      throw new Error('You do not have permission to access this identity verification screen.');
    return session;
  },
  configuration: async () => data(await ekycApi.configuration()),
  latest: async () => data(await ekycApi.latest()),
  get: async id => data(await ekycApi.get(id)),
  create: async (clientRequestId, consentVersion, expectedProvider) => data(await ekycApi.create({ clientRequestId, consent: true, consentVersion, expectedProvider })),
  submit: async (id, photos) => {
    const form = new FormData();
    for (const slot of ['front','back','selfie']) {
      const image = photos[slot];
      if (!image || !['image/jpeg', 'image/png'].includes(image.type) || image.size > 5 * 1024 * 1024) throw new Error('Capture three JPEG/PNG photos no larger than 5 MB each.');
      form.append(`${slot}Image`, image, `${slot}.${image.type === 'image/png' ? 'png' : 'jpg'}`);
    }
    return data(await ekycApi.submit(id, form));
  },
};
