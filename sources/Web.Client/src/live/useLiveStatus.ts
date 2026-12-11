import { useEffect, useState } from 'react'
import { live, type LiveStatus } from './connection'

export function useLiveStatus() {
  const [status, setStatus] = useState<LiveStatus>(live.status)
  useEffect(() => live.on('status', setStatus), [])
  return status
}
