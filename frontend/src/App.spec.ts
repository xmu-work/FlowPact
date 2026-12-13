import { mount } from '@vue/test-utils';

import App from './App.vue';
import { router } from './app/router';

describe('App', () => {
  it('renders the foundation landing page', async () => {
    await router.push('/');
    await router.isReady();

    const wrapper = mount(App, {
      global: {
        plugins: [router]
      }
    });

    expect(wrapper.text()).toContain('FlowPact');
    expect(wrapper.text()).toContain('业务实现尚未开始');
  });
});
