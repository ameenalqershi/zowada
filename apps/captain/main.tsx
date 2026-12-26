import { useEffect } from 'preact/hooks'
import { Bike, History, UserRound, WalletMinimal } from 'lucide-preact'
import { session } from '@shared/core'
import { Chat, mount, Notifications, Support, TabBar, TicketPage } from '@shared/ui'
import { load } from './state'
import { Delivery, Home, OfferSheet } from './work'
import { Account, Earnings, Login, Trips } from './account'

function Boot() { useEffect(() => { load(); const t = setInterval(load, 25000); return () => clearInterval(t) }, [session.value?.user.id]); return null }
mount([
  ['/', () => <Home />], ['/order/:id', p => <Delivery id={+p.id} />], ['/chat/:id', p => <Chat id={+p.id} quick={['أنا في الطريق إليك', 'وصلت، أنا عند الباب', 'أين المدخل؟']} />],
  ['/earnings', () => <Earnings />], ['/trips', () => <Trips />], ['/account', () => <Account />],
  ['/notifications', () => <Notifications to={n => n.kind === 'order' ? `/order/${n.refId}` : n.kind === 'chat' ? `/chat/${n.refId}` : n.kind === 'wallet' ? '/earnings' : n.kind === 'ticket' ? `/ticket/${n.refId}` : null} />],
  ['/support', () => <Support />], ['/ticket/:id', p => <TicketPage id={+p.id} />],
], () => <Login />, () => <><Boot /><OfferSheet /><TabBar items={[['/', Bike, 'العمل'], ['/earnings', WalletMinimal, 'الأرباح'], ['/trips', History, 'السجل'], ['/account', UserRound, 'حسابي']]} /></>)
