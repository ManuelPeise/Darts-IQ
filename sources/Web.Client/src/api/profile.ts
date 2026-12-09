import { api } from './client'
import type { PublicProfileDto, UpdateProfileRequest, UpdateVisibilityRequest, UserProfileDto } from './types'

export const profileApi = {
  me: () => api<UserProfileDto>('GET', '/api/Profile/Me'),

  update: (request: UpdateProfileRequest) => api<UserProfileDto>('PUT', '/api/Profile/Update', request),

  visibility: (request: UpdateVisibilityRequest) =>
    api<UserProfileDto>('PUT', '/api/Profile/Visibility', request),

  uploadPicture: (file: File) => {
    const form = new FormData()
    form.append('file', file)
    return api<UserProfileDto>('POST', '/api/Profile/Picture', form)
  },

  deletePicture: () => api<UserProfileDto>('DELETE', '/api/Profile/Picture'),

  user: (userId: number) => api<PublicProfileDto>('GET', `/api/Profile/User/${userId}`),
}
