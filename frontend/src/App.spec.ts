import { flushPromises, mount } from '@vue/test-utils';

import App from './App.vue';
import { clearCurrentUser } from './app/auth';
import { router } from './app/router';

describe('App', () => {
  beforeEach(async () => {
    window.localStorage.clear();
    clearCurrentUser();
    await router.push('/login');
    await router.isReady();
  });

  it('renders the login page for an anonymous visitor', async () => {
    const wrapper = mount(App, {
      global: {
        plugins: [router]
      }
    });
    await flushPromises();

    expect(wrapper.text()).toContain('FlowPact');
    expect(wrapper.text()).toContain('登录 FlowPact');
    expect(wrapper.text()).toContain('Mock 演示账号');
  });

  it('redirects protected diagram pages to login', async () => {
    await router.push('/diagrams');
    await flushPromises();

    expect(router.currentRoute.value.name).toBe('login');
    expect(router.currentRoute.value.query.redirect).toBe('/diagrams');
  });
});
