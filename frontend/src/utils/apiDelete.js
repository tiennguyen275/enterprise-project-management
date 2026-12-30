import api from '../services/api';

export async function deleteIfExists(url) {
  try {
    await api.delete(url);
  } catch (err) {
    if (err.response?.status !== 404) throw err;
  }
}
