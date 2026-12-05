import { TestBed } from '@angular/core/testing';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AuthStore } from './auth-store';
import { authInterceptor } from './auth.interceptor';

describe('Google session bootstrap', () => {
  let auth: AuthStore;
  let http: HttpTestingController;
  const navigateByUrl = vi.fn().mockResolvedValue(true);
  beforeEach(() => {
    localStorage.clear();
    sessionStorage.clear();
    navigateByUrl.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        { provide: Router, useValue: { navigateByUrl } },
      ],
    });
    auth = TestBed.inject(AuthStore);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => {
    http.verify();
    localStorage.clear();
    sessionStorage.clear();
  });
  it('authenticates profile lookup before the user profile is loaded', async () => {
    const pending = auth.startExternalSession('test-google-token', 3600, '/portal');
    expect(auth.isAuthenticated()).toBe(false);
    const req = http.expectOne((r) => r.url.endsWith('/api/auth/me'));
    expect(req.request.headers.get('Authorization')).toBe('Bearer test-google-token');
    req.flush({
      id: 'customer',
      email: 'customer@test.dev',
      fullName: 'Customer',
      roles: ['Customer'],
    });
    await pending;
    expect(auth.isAuthenticated()).toBe(true);
    expect(navigateByUrl).toHaveBeenCalledWith('/portal');
    auth.logout();
    expect(auth.isAuthenticated()).toBe(false);
    expect(localStorage.getItem('shop.token')).toBeNull();
  });
  it('clears application temporary storage while preserving unrelated keys', () => {
    localStorage.setItem('shop.draft', 'private');
    sessionStorage.setItem('shop.oauth', 'temporary');
    localStorage.setItem('unrelated.preference', 'keep');
    auth.logout();
    expect(localStorage.getItem('shop.draft')).toBeNull();
    expect(sessionStorage.getItem('shop.oauth')).toBeNull();
    expect(localStorage.getItem('unrelated.preference')).toBe('keep');
  });
  it('clears a rejected token without navigating into the portal', async () => {
    const pending = auth.startExternalSession('invalid-token', 3600, '/portal');
    const rejected = expect(pending).rejects.toBeDefined();
    http
      .expectOne((r) => r.url.endsWith('/api/auth/me'))
      .flush({}, { status: 401, statusText: 'Unauthorized' });
    await rejected;
    expect(auth.isAuthenticated()).toBe(false);
    expect(localStorage.getItem('shop.token')).toBeNull();
    expect(navigateByUrl).not.toHaveBeenCalled();
  });
});
