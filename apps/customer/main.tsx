import { useEffect } from 'preact/hooks'
import { House, ReceiptText, ShoppingBasket, UserRound } from 'lucide-preact'
import { session } from '@shared/core'
import { Chat, mount, Notifications, Support, TabBar, TicketPage } from '@shared/ui'
import { addresses, count, loadAddresses } from './state'
import { Browse, Home, Restaurant } from './browse'
import { CartPage } from './cart'
import { Orders, Track } from './orders'
import { Account, Addresses, AddressEdit, Coupons, Favorites, Login, TopUp, Wallet } from './account'

function Boot() { useEffect(() => { if (session.value && !addresses.value) loadAddresses() }, [session.value?.user.id]); return null }
mount([
  ['/', () => <Home />], ['/browse', () => <Browse />], ['/restaurant/:id', p => <Restaurant id={+p.id} />], ['/cart', () => <CartPage />],
  ['/orders', () => <Orders />], ['/order/:id', p => <Track id={+p.id} />],
  ['/chat/:id', p => <Chat id={+p.id} quick={['أنا بانتظارك عند الباب', 'اتصل عند الوصول', 'اتركه عند الحارس']} />],
  ['/account', () => <Account />], ['/addresses', () => <Addresses />], ['/address/:id', p => <AddressEdit id={+p.id} />], ['/wallet', () => <Wallet />], ['/topup', () => <TopUp />], ['/coupons', () => <Coupons />], ['/favorites', () => <Favorites />],
  ['/notifications', () => <Notifications to={n => n.kind === 'order' ? `/order/${n.refId}` : n.kind === 'chat' ? `/chat/${n.refId}` : n.kind === 'offer' ? '/coupons' : n.kind === 'wallet' ? '/wallet' : n.kind === 'ticket' ? `/ticket/${n.refId}` : null} />],
  ['/support', () => <Support />], ['/ticket/:id', p => <TicketPage id={+p.id} />],
], () => <Login />, () => <><Boot /><TabBar items={[['/', House, 'الرئيسية'], ['/cart', ShoppingBasket, 'السلة', count.value], ['/orders', ReceiptText, 'طلباتي'], ['/account', UserRound, 'حسابي']]} /></>)
