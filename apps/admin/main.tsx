import { LayoutDashboard, LayoutGrid, ReceiptText, Bike, UtensilsCrossed } from 'lucide-preact'
import { session } from '@shared/core'
import { Chat, mount, Notifications, TabBar, TicketPage } from '@shared/ui'
import { Dashboard, More } from './home'
import { OrderPage, Orders } from './orders'
import { Captains } from './captains'
import { Banners, MediaPage } from './ads'
import { MenuPage, RestaurantEdit, Restaurants } from './restaurants'
import { Audit, Broadcast, Categories, Coupons, Customers, Login, Reports, Reviews, Settings, Staff, Tickets, TopUps } from './manage'

mount([
  ['/', () => <Dashboard />], ['/orders', () => <Orders />], ['/order/:id', p => <OrderPage id={+p.id} />], ['/chat/:id', p => <Chat id={+p.id} />], ['/more', () => <More />],
  ['/captains', () => <Captains />], ['/restaurants', () => <Restaurants />], ['/restaurant/:id', p => <RestaurantEdit id={+p.id} />], ['/menu/:id', p => <MenuPage id={+p.id} />], ['/menu', () => <MenuPage id={session.value!.user.restaurantId!} tab />],
  ['/customers', () => <Customers />], ['/coupons', () => <Coupons />], ['/banners', () => <Banners />], ['/media', () => <MediaPage />], ['/categories', () => <Categories />], ['/reviews', () => <Reviews />], ['/tickets', () => <Tickets />], ['/topups', () => <TopUps />], ['/ticket/:id', p => <TicketPage id={+p.id} staff />],
  ['/reports', () => <Reports />], ['/staff', () => <Staff />], ['/settings', () => <Settings />], ['/broadcast', () => <Broadcast />], ['/audit', () => <Audit />],
  ['/notifications', () => <Notifications to={n => n.kind === 'order' ? `/order/${n.refId}` : n.kind === 'ticket' ? `/ticket/${n.refId}` : n.kind === 'topup' ? '/topups' : n.kind === 'ad' ? '/banners' : n.kind === 'captain' ? '/captains' : null} />],
], () => <Login />, () => <TabBar items={[['/', LayoutDashboard, 'اللوحة'], ['/orders', ReceiptText, 'الطلبات'], session.value!.user.role === 'Manager' ? ['/menu', UtensilsCrossed, 'القائمة'] : ['/captains', Bike, 'الكباتن'], ['/more', LayoutGrid, 'المزيد']]} />)
