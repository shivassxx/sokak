import type { CapacitorConfig } from '@capacitor/cli';

// iOS app shell around the web client (see Docs/iOS_Plan.md and Docs/iOS_Build.md).
// The bundle id here is the default; CI can override it with IOS_BUNDLE_ID.
const config: CapacitorConfig = {
  appId: 'com.sokak.okey',
  appName: 'Sokak Okey',
  webDir: 'dist',
  ios: {
    contentInset: 'never',
    backgroundColor: '#1b1410',
    // the game handles its own gestures; no rubber-band scrolling of the web view
    scrollEnabled: false,
  },
};

export default config;
