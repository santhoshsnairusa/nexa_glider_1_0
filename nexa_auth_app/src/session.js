export function expireRejectedSession(status, requestToken, storage, notify) {
  if (status !== 401 || !requestToken || storage.getItem('nexa_access_token') !== requestToken) return false

  storage.removeItem('nexa_access_token')
  storage.removeItem('nexa_refresh_token')
  storage.removeItem('nexa_refresh_token_id')
  notify()
  return true
}