"use client";

import { useSyncExternalStore } from "react";

// The developer's API token for every admin page (feedback, notices). sessionStorage: gone when the tab closes, shared
// between admin pages in the same tab. The key keeps its old name so a logged-in tab stays logged in.
const TOKEN_KEY = "feedbackAdminToken";

const listeners = new Set<() => void>();

export const adminTokenStore = {
  subscribe(listener: () => void) {
    listeners.add(listener);
    return () => { listeners.delete(listener); };
  },
  get: () => sessionStorage.getItem(TOKEN_KEY),
  set(value: string | null) {
    if (value) sessionStorage.setItem(TOKEN_KEY, value);
    else sessionStorage.removeItem(TOKEN_KEY);
    listeners.forEach((listener) => listener());
  },
};

// undefined while rendering on the server, null when logged out.
export function useAdminToken(): string | null | undefined {
  return useSyncExternalStore(adminTokenStore.subscribe, adminTokenStore.get, () => undefined);
}
