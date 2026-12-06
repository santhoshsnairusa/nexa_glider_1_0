import assert from 'node:assert/strict'
import { test } from 'node:test'
import { expireRejectedSession } from './session.js'

function createStorage(token) {
  const values = new Map([
    ['nexa_access_token', token],
    ['nexa_refresh_token', 'refresh'],
    ['nexa_refresh_token_id', 'refresh-id'],
  ])
  return {
    getItem: (key) => values.get(key) ?? null,
    removeItem: (key) => values.delete(key),
  }
}

test('a rejected current session is cleared and reported', () => {
  const storage = createStorage('current')
  let notifications = 0
  assert.equal(expireRejectedSession(401, 'current', storage, () => notifications++), true)
  assert.equal(storage.getItem('nexa_access_token'), null)
  assert.equal(storage.getItem('nexa_refresh_token'), null)
  assert.equal(storage.getItem('nexa_refresh_token_id'), null)
  assert.equal(notifications, 1)
})

test('a forbidden response does not clear an authenticated session', () => {
  const storage = createStorage('current')
  assert.equal(expireRejectedSession(403, 'current', storage, () => assert.fail()), false)
  assert.equal(storage.getItem('nexa_access_token'), 'current')
})

test('an old or anonymous request cannot clear a newer session', () => {
  const storage = createStorage('new')
  assert.equal(expireRejectedSession(401, 'old', storage, () => assert.fail()), false)
  assert.equal(expireRejectedSession(401, null, storage, () => assert.fail()), false)
  assert.equal(storage.getItem('nexa_access_token'), 'new')
})