import { describe, expect, it } from 'vitest';
import { previewNextPackageCode, resolvePackageTypeCode } from './packageCodeUtils';

describe('packageCodeUtils', () => {
  it('resolves package type short codes from lookup codes', () => {
    expect(resolvePackageTypeCode('BASIC')).toBe('BSC');
    expect(resolvePackageTypeCode('ADVANCED')).toBe('ADV');
    expect(resolvePackageTypeCode('PREMIUM')).toBe('PRM');
    expect(resolvePackageTypeCode('ENTERPRISE')).toBe('ENT');
    expect(resolvePackageTypeCode('CUSTOM')).toBe('CST');
    expect(resolvePackageTypeCode('PRO')).toBe('PRO');
  });

  it('previews PKG_{APP_CODE}_{PKG_TYPE}_{SEQUENCE} per application and package type', () => {
    expect(previewNextPackageCode('AUTH', 'BASIC', [])).toBe('PKG_AUTH_BSC_0001');
    expect(previewNextPackageCode('AUTH', 'BASIC', ['BASIC-TIER', 'PKG_AUTH_BSC_0001', 'PKG_AUTH_ADV_0004'])).toBe('PKG_AUTH_BSC_0002');
    expect(previewNextPackageCode('AUTH', 'ADVANCED', ['PKG_AUTH_BSC_0001'])).toBe('PKG_AUTH_ADV_0001');
    expect(previewNextPackageCode('NEX-PRJ-00001', 'PREMIUM', ['PKG_NEX-PRJ-00001_PRM_0009'])).toBe('PKG_NEX-PRJ-00001_PRM_0010');
  });
});
