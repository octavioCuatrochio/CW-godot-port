//! `Array.Sort` / `List.Sort` with a comparer: .NET's `ArraySortHelper<T>.IntrospectiveSort` (unstable introsort:
//! insertion sort up to 16 elements, heap sort at the depth limit). Where the game sorts with possible ties the
//! result order depends on this exact algorithm (PLAN.md 2.2).
use core::cmp::Ordering;

const INTROSORT_SIZE_THRESHOLD: usize = 16;

pub fn sort_by<T, F: FnMut(&T, &T) -> i32>(keys: &mut [T], mut cmp: F) {
    if keys.len() < 2 { return; }
    let depth_limit = 2 * (log2(keys.len() as u32) + 1);
    intro_sort(keys, depth_limit, &mut cmp);
}
/// For `Comparer<T>.Default` on types with a total order
pub fn sort<T: Ord>(keys: &mut [T]) { sort_by(keys, |a, b| match a.cmp(b) { Ordering::Less => -1, Ordering::Equal => 0, Ordering::Greater => 1 }) }

fn log2(mut value: u32) -> u32 { let mut r = 0; while value > 1 { value >>= 1; r += 1; } r }

fn swap_if_greater<T, F: FnMut(&T, &T) -> i32>(keys: &mut [T], cmp: &mut F, i: usize, j: usize) {
    if i != j && cmp(&keys[i], &keys[j]) > 0 { keys.swap(i, j); }
}

fn intro_sort<T, F: FnMut(&T, &T) -> i32>(mut keys: &mut [T], mut depth_limit: u32, cmp: &mut F) {
    let mut partition_size = keys.len();
    while partition_size > 1 {
        if partition_size <= INTROSORT_SIZE_THRESHOLD {
            if partition_size == 2 { swap_if_greater(keys, cmp, 0, 1); return; }
            if partition_size == 3 {
                swap_if_greater(keys, cmp, 0, 1); swap_if_greater(keys, cmp, 0, 2); swap_if_greater(keys, cmp, 1, 2);
                return;
            }
            insertion_sort(&mut keys[..partition_size], cmp);
            return;
        }
        if depth_limit == 0 { heap_sort(&mut keys[..partition_size], cmp); return; }
        depth_limit -= 1;
        let p = pick_pivot_and_partition(&mut keys[..partition_size], cmp);
        let (left, right) = keys.split_at_mut(p + 1);
        intro_sort(&mut right[..partition_size - (p + 1)], depth_limit, cmp);
        keys = left;
        partition_size = p;
    }
}

fn pick_pivot_and_partition<T, F: FnMut(&T, &T) -> i32>(keys: &mut [T], cmp: &mut F) -> usize {
    let hi = keys.len() - 1;
    let middle = hi >> 1;
    swap_if_greater(keys, cmp, 0, middle);
    swap_if_greater(keys, cmp, 0, hi);
    swap_if_greater(keys, cmp, middle, hi);
    // the pivot is moved to hi-1; compare against that slot
    keys.swap(middle, hi - 1);
    let pivot = hi - 1;
    let mut left = 0usize;
    let mut right = hi - 1;
    while left < right {
        loop { left += 1; if !(cmp(&keys[left], &keys[pivot]) < 0) { break; } }
        loop { right -= 1; if !(cmp(&keys[pivot], &keys[right]) < 0) { break; } }
        if left >= right { break; }
        keys.swap(left, right);
    }
    if left != hi - 1 { keys.swap(left, hi - 1); }
    left
}

fn heap_sort<T, F: FnMut(&T, &T) -> i32>(keys: &mut [T], cmp: &mut F) {
    let n = keys.len();
    let mut i = n >> 1;
    while i >= 1 { down_heap(keys, i, n, cmp); i -= 1; }
    let mut i = n;
    while i > 1 { keys.swap(0, i - 1); down_heap(keys, 1, i - 1, cmp); i -= 1; }
}

fn down_heap<T, F: FnMut(&T, &T) -> i32>(keys: &mut [T], mut i: usize, n: usize, cmp: &mut F) {
    // d = keys[i-1] is held by position; emulate with swaps along the path (the same final arrangement).
    while i <= n >> 1 {
        let mut child = 2 * i;
        if child < n && cmp(&keys[child - 1], &keys[child]) < 0 { child += 1; }
        // C#: if (!(comparer(d, keys[child-1]) < 0)) break; d is the element originally at i-1, carried down
        if !(cmp(&keys[i - 1], &keys[child - 1]) < 0) { break; }
        keys.swap(i - 1, child - 1);
        i = child;
    }
}

fn insertion_sort<T, F: FnMut(&T, &T) -> i32>(keys: &mut [T], cmp: &mut F) {
    for i in 0..keys.len() - 1 {
        let mut j = i as isize;
        // C#: t = keys[i+1]; while (j >= 0 && comparer(t, keys[j]) < 0) { keys[j+1] = keys[j]; j--; } keys[j+1] = t
        // equivalent adjacent swaps, comparing the carried element with keys[j]
        while j >= 0 && cmp(&keys[(j + 1) as usize], &keys[j as usize]) < 0 { keys.swap((j + 1) as usize, j as usize); j -= 1; }
    }
}
