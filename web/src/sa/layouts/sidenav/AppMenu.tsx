import { basePath } from '../../helpers'
import { scrollToElement } from '../../helpers/layout'
import type { MenuItemType } from '../../types/layout'
import { useLocation } from 'react-router'
import { useEffect, useState } from 'react'
import { Collapse } from 'react-bootstrap'

const MenuItemWithChildren = ({
  item,
  openMenuKey,
  setOpenMenuKey,
  level = 0,
  openKeys,
  onKies,
}: {
  onKies?: () => void
  item: MenuItemType
  openMenuKey: string | null
  setOpenMenuKey: (key: string | null) => void
  level?: number
  openKeys?: Set<string>
}) => {
  const { pathname, search } = useLocation()
  const isTopLevel = level === 0

  const [localOpen, setLocalOpen] = useState(false)
  const [didAutoOpen, setDidAutoOpen] = useState(false)
  const [manualOpen, setManualOpen] = useState<boolean | null>(null)

  const isChildActive = (children: MenuItemType[]): boolean =>
    children.some((child) => child.url === pathname + search || (child.children && isChildActive(child.children)))

  const isActive = isChildActive(item.children || [])

  const isOpen = manualOpen !== null ? manualOpen : openKeys?.has(item.key) ? true : isTopLevel ? openMenuKey === item.key : localOpen

  useEffect(() => {
    if (isTopLevel && isActive && !didAutoOpen) {
      setOpenMenuKey(item.key)
      setDidAutoOpen(true)
    }
    if (!isTopLevel && isActive && !didAutoOpen) {
      setLocalOpen(true)
      setDidAutoOpen(true)
    }
  }, [isActive, isTopLevel, item.key, setOpenMenuKey, didAutoOpen])

  const toggleOpen = () => {
    setManualOpen((prev) => !(prev ?? isOpen))
    if (isTopLevel) {
      setOpenMenuKey(manualOpen ? null : item.key)
    } else {
      setLocalOpen(!isOpen)
    }
  }

  return (
    <li className={`nav-item has-ul ${!isOpen && isActive ? 'active' : ''}`}>
      <a onClick={toggleOpen} aria-expanded={isOpen} role="button" tabIndex={0}
        onKeyDown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); toggleOpen() } }}>
        {item.icon && (
          <svg className="sa-icon" aria-hidden="true">
            <use href={basePath + item.icon}></use>
          </svg>
        )}
        <span className="nav-link-text">{item.label}</span>
        <div className="ms-auto">
          {item.badge && <span className={`badge me-4 ${item.badge.variant}`}>{item.badge.text}</span>}
          <span className="collapse-sign">
            <svg className="sa-icon" aria-hidden="true"><use href={`${basePath}/icons/sprite.svg#chevron-up`}></use></svg>
          </span>
        </div>
      </a>
      <Collapse in={isOpen}>
        <div>
          <ul className="d-flex">
            {(item.children || []).map((child, index) =>
              child.children ? (
                <MenuItemWithChildren
                  key={`${child.key}-child-${index}`}
                  item={child}
                  openMenuKey={openMenuKey}
                  setOpenMenuKey={setOpenMenuKey}
                  level={level + 1}
                  onKies={onKies}
                />
              ) : (
                <MenuItem key={`${child.key}-leaf-${index}`} item={child} onKies={onKies} exact />
              ),
            )}
          </ul>
        </div>
      </Collapse>
    </li>
  )
}

const MenuItem = ({ item, onKies, exact }: { item: MenuItemType; onKies?: () => void; exact?: boolean }) => {
  const { pathname, search } = useLocation()
  const isActive = item.categorie !== undefined
    ? (pathname === '/' && (new URLSearchParams(search).get('categorie') ?? '') === item.categorie) || (item.categorie === '' && pathname.startsWith('/detail'))
    : exact ? item.url === pathname + search : Boolean(item.url && pathname.startsWith(item.url))

  return (
    <li className={`${isActive ? 'active' : ''}`}>
      <a target={item.target} href={`#${item.url ?? '/'}`} className={`${isActive ? 'active' : ''}`} aria-current={isActive ? 'page' : undefined} onClick={onKies}>
        {item.emoji && <span className="menu-emoji" aria-hidden="true">{item.emoji}</span>}
        {item.icon && (
          <svg className="sa-icon" aria-hidden="true">
            <use href={basePath + item.icon}></use>
          </svg>
        )}
        <span className="nav-link-text">{item.label}</span>
        {item.badge && <span className={`badge badge-end ms-auto ${item.badge.variant}`}>{item.badge.text}</span>}
      </a>
    </li>
  )
}

const AppMenu = ({ menuItems, openKeys, onKies }: { menuItems: MenuItemType[]; openKeys?: Set<string>; onKies?: () => void }) => {
  const [openMenuKey, setOpenMenuKey] = useState<string | null>(null)

  const scrollToActiveLink = () => {
    const activeItem: HTMLAnchorElement | null = document.querySelector('li.active')
    if (activeItem) {
      const simpleBarContent = document.querySelector('#sidenav .simplebar-content-wrapper')
      if (simpleBarContent) {
        const offset = activeItem.offsetTop - window.innerHeight * 0.4
        scrollToElement(simpleBarContent, offset, 500)
      }
    }
  }

  useEffect(() => {
    setTimeout(() => scrollToActiveLink(), 100)
  }, [])

  return (
    <ul className="nav-menu">
      {menuItems.map((item, index) =>
        item.isTitle ? (
          <li className="nav-title" key={`${item.key}-title-${index}`}>
            <span>{item.label}</span>
          </li>
        ) : item.children ? (
          <MenuItemWithChildren
            key={`${item.key}-group-${index}`}
            item={item}
            openMenuKey={openMenuKey}
            setOpenMenuKey={setOpenMenuKey}
            openKeys={openKeys}
            onKies={onKies}
          />
        ) : (
          <MenuItem key={`${item.key}-item-${index}`} item={item} onKies={onKies} />
        ),
      )}
    </ul>
  )
}

export default AppMenu
