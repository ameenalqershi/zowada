import { put, session, setUser, toast, User } from './core'
import { Avatar, PhotoField } from './media'
export { Avatar }
/** Saves the new picture as soon as the upload ends. */
export function AvatarEdit() {
  const save = (url: string | null) => put<User>('/me/avatar', { url }).then(u => { setUser(u); toast(url ? 'تغيّرت صورتك' : 'أُزيلت الصورة') }, e => toast(e.message, 'bad'))
  return <PhotoField kind="avatar" library={false} v={session.value?.user.avatarUrl} set={save} />
}
