import { useSyncExternalStore } from 'react'
import { deviceStore } from '@/api/deviceStore'

/** Board-Modus: eingerichtetes Eingabegerät (oder null) und ob die API es abgelehnt hat. */
export function useDevice() {
  return useSyncExternalStore(deviceStore.subscribe, () => deviceStore.state)
}
